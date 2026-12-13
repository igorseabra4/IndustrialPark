using HipHopFile;
using IndustrialPark.SaveFile;
using Newtonsoft.Json;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Xunit;

namespace IndustrialParkTest;

public class SaveFilePs2Tests
{
    private static PropertyDescriptor Property(object component, string name) =>
        TypeDescriptor.GetConverter(component).GetProperties(component).Cast<PropertyDescriptor>().Single(p => p.DisplayName == name);

    private static object Group(object component, string name) => Property(component, name).GetValue(component);

    internal static void Put(byte[] data, int start, int width, uint value)
    {
        for (int i = 0; i < width; i++)
        {
            int position = start + i;
            byte mask = (byte)(1 << (position % 8));
            data[position / 8] = (byte)((data[position / 8] & ~mask) | (((value >> i) & 1) != 0 ? mask : 0));
        }
    }

    [Fact]
    public void PlayerAndCounterFieldsEditNativePs2BitsAndSurviveSaveWithChecksum()
    {
        byte[] playerData = Enumerable.Repeat((byte)0xA5, 328).ToArray();
        Put(playerData, 0, 1, 1);
        Put(playerData, 1, 32, 6);
        Put(playerData, 33, 32, 2);
        Put(playerData, 65, 32, 12345);
        for (int i = 0; i < 15; i++)
        {
            Put(playerData, 145 + 64 * i, 32, (uint)(i + 1));
            Put(playerData, 177 + 64 * i, 32, (uint)(100 + i));
        }
        byte[] counterData = Enumerable.Repeat((byte)0xA5, 480).ToArray();
        Put(counterData, 0, 1, 1);
        for (int i = 0; i < 116; i++)
            Put(counterData, 1 + 16 * i, 16, unchecked((ushort)(-1000 + i)));
        Put(counterData, 1857, 32, 0xABCD0201);
        var manager = new SaveFileManager { Blocks = new List<Block>
        {
            new Section_GDAT(),
            new Section_PLYR { Data = playerData.ToArray(), SavePlatform = Platform.PS2 },
            new Section_CNTR(SaveFileGame.BFBB) { Data = counterData.ToArray(), SavePlatform = Platform.PS2 }
        } };
        string path = Path.Combine(Path.GetTempPath(), "HansPs2_" + Guid.NewGuid().ToString("N"));
        try
        {
            manager.WriteFile(path, SaveFileGame.BFBB, Platform.PS2, out _);
            manager.ReadFile(path, SaveFileGame.BFBB, Platform.PS2);
            var player = manager.Blocks.OfType<Section_PLYR>().Single();
            var counters = manager.Blocks.OfType<Section_CNTR>().Single();
            Assert.Equal(Platform.PS2, player.SavePlatform);
            object inventory = Group(player.Fields, "Player and inventory");
            Assert.Equal(6L, Property(inventory, "Maximum Health").GetValue(inventory));
            Assert.Equal(2L, Property(inventory, "Current Player").GetValue(inventory));
            Assert.Equal(12345L, Property(inventory, "Shiny Objects").GetValue(inventory));
            object levels = Group(player.Fields, "Per-level inventory");
            var levelProperties = TypeDescriptor.GetConverter(levels).GetProperties(levels);
            Assert.Equal(15, levelProperties.Count);
            for (int i = 0; i < 15; i++)
            {
                object level = levelProperties[i].GetValue(levels);
                Assert.Equal((long)i + 1, Property(level, "Patrick's Socks").GetValue(level));
                Assert.Equal((long)100 + i, Property(level, "Level Pickups").GetValue(level));
            }
            var shiny = Property(inventory, "Shiny Objects");
            shiny.SetValue(inventory, (long)uint.MaxValue);
            Put(playerData, 65, 32, uint.MaxValue);
            Assert.Throws<ArgumentOutOfRangeException>(() => shiny.SetValue(inventory, -1L));
            Assert.Throws<ArgumentOutOfRangeException>(() => shiny.SetValue(inventory, (long)uint.MaxValue + 1));
            object tutorials = Group(player.Fields, "Out-of-bounds tutorials triggered");
            Property(tutorials, "GL01").SetValue(tutorials, 0L);
            Put(playerData, 1156, 1, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => Property(tutorials, "GL01").SetValue(tutorials, 2L));
            var reminder = Property(counters.Fields, "REMINDER_SOCK_CNTR");
            Assert.Equal(-885L, reminder.GetValue(counters.Fields));
            reminder.SetValue(counters.Fields, -32768L);
            Put(counterData, 1841, 16, 0x8000);
            Assert.Throws<ArgumentOutOfRangeException>(() => reminder.SetValue(counters.Fields, -32769L));
            object cheats = Group(counters.Fields, "Cheats");
            Assert.Equal(513L, Property(cheats, "Flags").GetValue(cheats));
            Assert.Equal(1L, Property(cheats, "Bubble Bowl").GetValue(cheats));
            Property(cheats, "Cruise Bubble").SetValue(cheats, 1L);
            Assert.Equal(1537L, Property(cheats, "Flags").GetValue(cheats));
            Put(counterData, 1857, 32, 0xABCD0601);
            Assert.Equal(counterData, counters.Data);
            Property(cheats, "Flags").SetValue(cheats, 65535L);
            Put(counterData, 1857, 32, 0xABCDFFFF);
            Assert.Equal(1L, Property(cheats, "Swap Camera Up/Down").GetValue(cheats));
            Assert.Equal(playerData, player.Data);
            Assert.Equal(counterData, counters.Data);
            manager.WriteFile(path, SaveFileGame.BFBB, Platform.PS2, out string comment);
            Assert.Null(comment);
            byte[] saved = File.ReadAllBytes(path);
            Assert.Equal(saved.Length, BinaryPrimitives.ReadInt32LittleEndian(saved.AsSpan(8)));
            Assert.Equal(Section_GDAT.CalculateChecksum(saved.AsSpan(16)), BinaryPrimitives.ReadUInt32LittleEndian(saved.AsSpan(12)));
            manager.ReadFile(saved, SaveFileGame.BFBB, Platform.PS2);
            Assert.Equal(playerData, manager.Blocks.OfType<Section_PLYR>().Single().Data);
            Assert.Equal(counterData, manager.Blocks.OfType<Section_CNTR>().Single().Data);
            manager.WriteFile(path, SaveFileGame.BFBB, Platform.GameCube, out string conversionWarning);
            Assert.Contains("GCI data", conversionWarning);
            byte[] converted = File.ReadAllBytes(path);
            var gameCube = new SaveFileManager();
            gameCube.ReadFile(new byte[0x6040].Concat(converted).ToArray(), SaveFileGame.BFBB, Platform.GameCube);
            var bigPlayer = gameCube.Blocks.OfType<Section_PLYR>().Single();
            object bigInventory = Group(bigPlayer.Fields, "Player and inventory");
            Assert.Equal((long)uint.MaxValue, Property(bigInventory, "Shiny Objects").GetValue(bigInventory));
            var bigCounters = gameCube.Blocks.OfType<Section_CNTR>().Single();
            Assert.Equal(-32768L, Property(bigCounters.Fields, "REMINDER_SOCK_CNTR").GetValue(bigCounters.Fields));
            object bigCheats = Group(bigCounters.Fields, "Cheats");
            Assert.Equal(65535L, Property(bigCheats, "Flags").GetValue(bigCheats));
            gameCube.WriteFile(path, SaveFileGame.BFBB, Platform.PS2, out _);
            Assert.Equal(saved, File.ReadAllBytes(path));
            Assert.Equal(playerData, player.Data);
            Assert.Equal(counterData, counters.Data);
            var copy = JsonConvert.DeserializeObject<Section_PLYR>(JsonConvert.SerializeObject(player));
            Assert.Equal(Platform.PS2, copy.SavePlatform);
            copy.LoadFields();
            object copiedInventory = Group(copy.Fields, "Player and inventory");
            Assert.Equal((long)uint.MaxValue, Property(copiedInventory, "Shiny Objects").GetValue(copiedInventory));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
