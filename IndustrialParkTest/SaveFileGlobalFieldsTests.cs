using HipHopFile;
using IndustrialPark.SaveFile;
using Newtonsoft.Json;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace IndustrialParkTest;

public class SaveFileGlobalFieldsTests
{
    private static PropertyDescriptorCollection Properties(object component) => TypeDescriptor.GetConverter(component).GetProperties(component);

    private static object Group(object component, string name)
    {
        var property = Properties(component).Cast<PropertyDescriptor>().Single(p => string.Equals(p.DisplayName, name, StringComparison.OrdinalIgnoreCase));
        Assert.True(property.Converter.GetPropertiesSupported());
        return property.GetValue(component);
    }

    private static PropertyDescriptor Field(object component, string name) => Properties(component).Cast<PropertyDescriptor>().Single(p => string.Equals(p.DisplayName, name, StringComparison.OrdinalIgnoreCase));

    // Independent xSerial fixture: numeric bytes are big-endian, each byte is written LSB-first.
    private static void Put(byte[] data, int start, int width, uint value)
    {
        for (int i = 0; i < width; i++)
        {
            int valueBit = width == 1 ? 0 : (width / 8 - 1 - i / 8) * 8 + i % 8;
            int bit = start + i;
            int index = bit / 32 * 4 + 3 - bit % 32 / 8;
            byte mask = (byte)(1 << (bit % 8));
            data[index] = (byte)((data[index] & ~mask) | (((value >> valueBit) & 1) != 0 ? mask : 0));
        }
    }

    [Fact]
    public void PlayerFieldsMatchGameOrderAndEditOnlyTheirBits()
    {
        byte[] data = Enumerable.Repeat((byte)0xA5, 328).ToArray();
        Put(data, 0, 1, 1);
        Put(data, 1, 32, 6);
        Put(data, 33, 32, 2);
        Put(data, 65, 32, 12345);
        Put(data, 97, 32, 42);
        Put(data, 129, 8, 1);
        Put(data, 137, 8, 0);
        for (int i = 0; i < 15; i++)
        {
            Put(data, 145 + 64 * i, 32, (uint)(i + 1));
            Put(data, 177 + 64 * i, 32, (uint)(100 + i));
        }
        Put(data, 1105, 32, 80);
        var section = new Section_PLYR { Data = data.ToArray() };
        section.LoadFields();
        var fields = section.Fields;
        object inventory = Group(fields, "Player and inventory");
        Assert.Equal(6L, Field(inventory, "Maximum health").GetValue(inventory));
        Assert.Equal(2L, Field(inventory, "Current player").GetValue(inventory));
        Assert.Equal(12345L, Field(inventory, "Shiny objects").GetValue(inventory));
        Assert.Equal(42L, Field(inventory, "Golden spatulas").GetValue(inventory));
        Assert.Equal(1L, Field(inventory, "Bubble Bowl").GetValue(inventory));
        Assert.Equal(0L, Field(inventory, "Cruise Bubble").GetValue(inventory));
        Assert.Equal(80L, Field(inventory, "Total Patrick's socks").GetValue(inventory));
        object levels = Group(fields, "Per-level inventory");
        var groups = Properties(levels).Cast<PropertyDescriptor>().ToArray();
        Assert.Equal(15, groups.Length);
        for (int i = 0; i < groups.Length; i++)
        {
            object level = groups[i].GetValue(levels);
            Assert.Equal((long)i + 1, Field(level, "Patrick's socks").GetValue(level));
            Assert.Equal((long)100 + i, Field(level, "Level pickups").GetValue(level));
        }
        Assert.Equal(data, section.Data);
        var shiny = Field(inventory, "Shiny objects");
        shiny.SetValue(inventory, (long)uint.MaxValue);
        Put(data, 65, 32, uint.MaxValue);
        Assert.Equal(data, section.Data);
        Assert.Same(fields, section.Fields);
        Assert.Throws<ArgumentOutOfRangeException>(() => shiny.SetValue(inventory, (long)uint.MaxValue + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => shiny.SetValue(inventory, -1L));
        object cutscenes = Group(fields, "Played cutscenes");
        Assert.Equal(14, Properties(cutscenes).Count);
        Field(cutscenes, "cin_sh_barrel").SetValue(cutscenes, 1L);
        Put(data, 1150, 1, 1);
        object tutorials = Group(fields, "Out-of-bounds tutorials triggered");
        Assert.Equal(6, Properties(tutorials).Count);
        Field(tutorials, "GL01").SetValue(tutorials, 0L);
        Put(data, 1156, 1, 0);
        Assert.Equal(data, section.Data);
        Assert.Throws<ArgumentOutOfRangeException>(() => Field(tutorials, "GL01").SetValue(tutorials, 2L));
        var power = Field(inventory, "Bubble Bowl");
        power.SetValue(inventory, 255L);
        Put(data, 129, 8, 255);
        Assert.Throws<ArgumentOutOfRangeException>(() => power.SetValue(inventory, 256L));
        Assert.Equal(data, section.Data);
        section.Data = new byte[328];
        Assert.Equal(0L, shiny.GetValue(inventory));
        shiny.SetValue(inventory, 10L);
        Assert.Equal(10L, shiny.GetValue(inventory));
        Assert.DoesNotContain("\"Fields\"", JsonConvert.SerializeObject(section));
    }

    [Fact]
    public void CounterFieldsMatchTaskCountsSignedValuesAndCheatMasks()
    {
        byte[] data = Enumerable.Repeat((byte)0xA5, 480).ToArray();
        Put(data, 0, 1, 1);
        for (int i = 0; i < 116; i++)
            Put(data, 1 + 16 * i, 16, unchecked((ushort)(-1000 + i)));
        Put(data, 1857, 32, 0xABCD0201);
        var section = new Section_CNTR(SaveFileGame.BFBB) { Data = data.ToArray() };
        section.LoadFields();
        var fields = section.Fields;
        object portals = Group(fields, "Portal task counters");
        int index = 0;
        for (int world = 0; world < 15; world++)
        {
            object group = Properties(portals)[world].GetValue(portals);
            int expected = world == 4 || world == 8 ? 1 : world == 12 ? 2 : 8;
            Assert.Equal(expected, Properties(group).Count);
            foreach (PropertyDescriptor property in Properties(group))
                Assert.Equal((long)-1000 + index++, property.GetValue(group));
        }
        Assert.Equal(100, index);
        object robots = Group(fields, "Robot counters");
        Assert.Equal(15, Properties(robots).Count);
        Assert.Equal(-900L, Field(robots, "HB09 ROBOT COUNTER 01").GetValue(robots));
        Assert.Equal(-886L, Field(robots, "HB09 ROBOT COUNTER 15").GetValue(robots));
        Assert.Equal(-885L, Field(fields, "REMINDER_SOCK_CNTR").GetValue(fields));
        Assert.Equal(data, section.Data);
        object lastWorld = Group(portals, "Mr. Krabs");
        Field(lastWorld, "Task 08").SetValue(lastWorld, -32768L);
        Put(data, 1585, 16, 0x8000);
        Assert.Equal(data, section.Data);
        Assert.Throws<ArgumentOutOfRangeException>(() => Field(lastWorld, "Task 08").SetValue(lastWorld, 32768L));
        Assert.Throws<ArgumentOutOfRangeException>(() => Field(lastWorld, "Task 08").SetValue(lastWorld, -32769L));
        object cheats = Group(fields, "Cheats");
        Assert.Equal(513L, Field(cheats, "Flags").GetValue(cheats));
        Assert.Equal(1L, Field(cheats, "Bubble Bowl").GetValue(cheats));
        Field(cheats, "Cruise Bubble").SetValue(cheats, 1L);
        Put(data, 1857, 32, 0xABCD0601);
        Assert.Equal(1537L, Field(cheats, "Flags").GetValue(cheats));
        Assert.Equal(data, section.Data);
        Field(cheats, "Flags").SetValue(cheats, 65535L);
        Put(data, 1857, 32, 0xABCDFFFF);
        Assert.Equal(data, section.Data);
        Assert.Equal(1L, Field(cheats, "Swap camera up/down").GetValue(cheats));
        Assert.Throws<ArgumentOutOfRangeException>(() => Field(cheats, "Flags").SetValue(cheats, 65536L));
        Assert.DoesNotContain("\"Fields\"", JsonConvert.SerializeObject(section));
    }

    private static byte[] Gci()
    {
        using var stream = new MemoryStream();
        stream.Write(new byte[0x6040]);
        void Block(string id, byte[] payload)
        {
            stream.Write(Encoding.ASCII.GetBytes(id));
            byte[] size = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(size, payload.Length);
            stream.Write(size);
            stream.Write(size);
            stream.Write(payload);
        }
        stream.Write(Encoding.ASCII.GetBytes("GDAT"));
        stream.Write(new byte[] { 0, 0, 0, 1, 0, 0, 3, 80, 0, 0, 0, 0 });
        Block("PLYR", new byte[328]);
        Block("CNTR", new byte[480]);
        stream.Write(new byte[4]);
        return stream.ToArray();
    }

    [Fact]
    public void GlobalEditsAreLoadedAutomaticallyAndSurviveFileSaveWithChecksum()
    {
        var manager = new SaveFileManager();
        manager.ReadFile(Gci(), SaveFileGame.BFBB, Platform.GameCube);
        var player = manager.Blocks.OfType<Section_PLYR>().Single();
        var counters = manager.Blocks.OfType<Section_CNTR>().Single();
        Assert.NotNull(player.Fields);
        Assert.NotNull(counters.Fields);
        object inventory = Group(player.Fields, "Player and inventory");
        Field(inventory, "Shiny objects").SetValue(inventory, 54321L);
        Field(counters.Fields, "REMINDER_SOCK_CNTR").SetValue(counters.Fields, -123L);
        string path = Path.Combine(Path.GetTempPath(), "HansGlobalFields_" + Guid.NewGuid().ToString("N") + ".gci");
        try
        {
            manager.WriteFile(path, SaveFileGame.BFBB, Platform.GameCube, out _);
            byte[] saved = File.ReadAllBytes(path);
            int size = BinaryPrimitives.ReadInt32BigEndian(saved.AsSpan(0x6048));
            Assert.Equal(Section_GDAT.CalculateChecksum(saved.AsSpan(0x6050, size - 16)), BinaryPrimitives.ReadUInt32BigEndian(saved.AsSpan(0x604C)));
            var reloaded = new SaveFileManager();
            reloaded.ReadFile(saved, SaveFileGame.BFBB, Platform.GameCube);
            var savedPlayer = reloaded.Blocks.OfType<Section_PLYR>().Single();
            var savedCounters = reloaded.Blocks.OfType<Section_CNTR>().Single();
            Assert.Equal(player.Data, savedPlayer.Data);
            Assert.Equal(counters.Data, savedCounters.Data);
            object savedInventory = Group(savedPlayer.Fields, "Player and inventory");
            Assert.Equal(54321L, Field(savedInventory, "Shiny objects").GetValue(savedInventory));
            Assert.Equal(-123L, Field(savedCounters.Fields, "REMINDER_SOCK_CNTR").GetValue(savedCounters.Fields));
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void OtherFormatsDoNotAutomaticallyExposeBfbbGameCubeLayout()
    {
        var manager = new SaveFileManager();
        manager.ReadFile(Gci(), SaveFileGame.Incredibles, Platform.GameCube);
        Assert.Null(manager.Blocks.OfType<Section_PLYR>().Single().Fields);
        Assert.Null(manager.Blocks.OfType<Section_CNTR>().Single().Fields);
    }
}
