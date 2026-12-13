using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using static IndustrialPark.SaveFile.SaveFileScene;

namespace IndustrialPark.SaveFile;

[TypeConverter(typeof(SaveFileFieldsConverter))]
public sealed class SaveFileFields
{
    private readonly Func<byte[]> getData;
    private readonly Action<byte[]> setData;
    private readonly List<PropertyDescriptor> properties = new List<PropertyDescriptor>();
    private readonly string name;
    private readonly Endianness endian;
    private readonly List<(string Name, DataType Type, int Offset)> layout;

    private SaveFileFields(string name, Func<byte[]> getData, Action<byte[]> setData, Endianness endian,
        List<(string Name, DataType Type, int Offset)> layout = null)
    {
        this.name = name;
        this.getData = getData;
        this.setData = setData;
        this.endian = endian;
        this.layout = layout ?? new List<(string Name, DataType Type, int Offset)>();
    }

    internal PropertyDescriptorCollection Properties => new PropertyDescriptorCollection(properties.ToArray(), true);
    public override string ToString() => name;

    internal byte[] ConvertTo(Endianness target)
    {
        byte[] result = ConvertSerialWords(getData(), endian, target);
        foreach (var field in layout)
            ReadField(field.Name, field.Type, field.Offset).WriteTo(result, target);
        return result;
    }

    private SaveFileFields Group(string name)
    {
        var group = new SaveFileFields(name, getData, setData, endian, layout);
        properties.Add(new SceneInstanceProperty("Group" + properties.Count, name, typeof(SaveFileFields), typeof(SaveFileFields),
            name, () => group, null));
        return group;
    }

    private SceneField ReadField(string name, DataType type, int offset)
    {
        var reader = new BitReader(getData(), endian);
        for (int remaining = offset; remaining > 0; remaining -= Math.Min(remaining, 32))
            reader.ReadBits(Math.Min(remaining, 32));
        uint bits = type switch
        {
            DataType.Bit1 => reader.ReadB1(),
            DataType.U8 => reader.ReadByte(),
            DataType.S16 or DataType.U16 => reader.ReadUInt16(),
            DataType.U32 => reader.ReadUInt32(),
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return new SceneField(name, type, offset, bits, endian);
    }

    private void Field(string name, DataType type, ref int offset, string description = "", bool convert = true)
    {
        int start = offset;
        if (convert)
            layout.Add((name, type, start));
        int width = BitWidth(type);
        long min = type == DataType.S16 ? short.MinValue : 0;
        long max = type == DataType.S16 ? short.MaxValue : (1L << width) - 1;
        properties.Add(new SceneInstanceProperty("Field" + properties.Count, name, typeof(SaveFileFields), typeof(long),
            $"Serial bits {start}..{start + width - 1} ({type}). Allowed: {min}..{max}. {description}",
            () => ReadField(name, type, start).IntegerValue,
            value =>
            {
                if (value is not long integer)
                    throw new ArgumentException("Enter an integer.", nameof(value));
                var field = ReadField(name, type, start);
                field.IntegerValue = integer;
                byte[] data = getData().ToArray();
                field.WriteTo(data);
                setData(data);
            }));
        offset += width;
    }

    private static readonly string[] Levels =
    {
        "Bikini Bottom", "Jellyfish Fields", "Downtown Bikini Bottom", "Goo Lagoon", "Poseidome",
        "Rock Bottom", "Mermalair", "Sand Mountain", "Industrial Park", "Kelp Forest",
        "Flying Dutchman's Graveyard", "SpongeBob's Dream", "Chum Bucket Lab", "Playground", "Start"
    };

    internal static SaveFileFields Player(Func<byte[]> getData, Action<byte[]> setData, Endianness endian)
    {
        if (getData().Length != 0x148)
            throw new InvalidDataException("BFBB PLYR requires a 328-byte buffer.");
        var root = new SaveFileFields("BFBB player state", getData, setData, endian);
        int offset = 0;
        root.Field("Saved", DataType.Bit1, ref offset, "When zero, zSceneLoad ignores this block's other fields.");
        var inventory = root.Group("Player and inventory");
        inventory.Field("Maximum Health", DataType.U32, ref offset);
        inventory.Field("Current Player", DataType.U32, ref offset, "0 = SpongeBob, 1 = Patrick, 2 = Sandy.");
        inventory.Field("Shiny Objects", DataType.U32, ref offset);
        inventory.Field("Golden Spatulas", DataType.U32, ref offset);
        inventory.Field("Bubble Bowl", DataType.U8, ref offset, "globals.player.g.PowerUp[0]; normally 0 or 1.");
        inventory.Field("Cruise Bubble", DataType.U8, ref offset, "globals.player.g.PowerUp[1]; normally 0 or 1.");
        var levels = root.Group("Per-level inventory");
        foreach (string level in Levels)
        {
            var group = levels.Group(level);
            group.Field("Patrick's Socks", DataType.U32, ref offset);
            group.Field("Level Pickups", DataType.U32, ref offset);
        }
        inventory.Field("Total Patrick's Socks", DataType.U32, ref offset);
        var cutscenes = root.Group("Played Cutscenes");
        foreach (string cutscene in new[] { "cin_1", "cin_2", "cin_3", "cin_4", "cin_5", "cin_6", "cin_7", "cin_8", "cin_9", "cin_10", "cin_11", "cin_mm_post_death", "cin_mm_scare", "cin_sh_barrel" })
            cutscenes.Field(cutscene, DataType.Bit1, ref offset);
        var tutorials = root.Group("Out-of-bounds tutorials triggered");
        foreach (string scene in new[] { "Global", "HB01", "JF01", "JF03", "BB01", "GL01" })
            tutorials.Field(scene, DataType.Bit1, ref offset);
        return root;
    }

    internal static SaveFileFields Counters(Func<byte[]> getData, Action<byte[]> setData, Endianness endian)
    {
        if (getData().Length != 0x1E0)
            throw new InvalidDataException("BFBB CNTR requires a 480-byte buffer.");
        var root = new SaveFileFields("BFBB global counters", getData, setData, endian);
        int offset = 0;
        root.Field("Saved", DataType.Bit1, ref offset, "When zero, zSceneLoad ignores this block's other fields.");
        var portals = root.Group("Portal task counters");
        for (int world = 0; world < 15; world++)
        {
            string name = world == 13 ? "Patrick" : world == 14 ? "Mr. Krabs" : Levels[world];
            var group = portals.Group(name);
            int count = world == 4 || world == 8 ? 1 : world == 12 ? 2 : 8;
            for (int task = 1; task <= count; task++)
                group.Field($"Task {task:D2}", DataType.S16, ref offset, "Portal/spatula task counter");
        }
        var robots = root.Group("Robot counters");
        for (int i = 1; i <= 15; i++)
            robots.Field($"HB09 ROBOT COUNTER {i:D2}", DataType.S16, ref offset, Levels[i - 1]);
        root.Field("REMINDER_SOCK_CNTR", DataType.S16, ref offset);
        var cheats = root.Group("Cheats");
        root.layout.Add(("Saved cheat word", DataType.U32, offset));
        // zGameExtras_Save writes a 32-bit value masked to 0xFFFF. Preserve the upper 16 bits.
        int flagsStart = offset + (endian == Endianness.Big ? 16 : 0);
        offset = flagsStart;
        cheats.Field("Flags", DataType.U16, ref offset, "g_flg_chEnabled & 0xFFFF; the game ORs these flags into its current cheat flags.", false);
        string[] names = { "Add Spatulas", "Add Shiny Objects / Cha-Ching", "Unknown bit 2", "Unknown bit 3", "Unknown bit 4", "Unknown bit 5", "Unknown bit 6", "Unknown bit 7", "Restore Health", "Bubble Bowl", "Cruise Bubble", "Expert Mode", "Swap Camera Left/Right", "Swap Camera Up/Down", "Unknown bit 14", "Unknown bit 15" };
        for (int bit = 0; bit < 16; bit++)
        {
            int position = flagsStart + (endian == Endianness.Big ? 1 - bit / 8 : bit / 8) * 8 + bit % 8;
            cheats.Field(names[bit], DataType.Bit1, ref position, $"Cheat mask 0x{1 << bit:X4}.", false);
        }
        return root;
    }
}

public sealed class SaveFileFieldsConverter : ExpandableObjectConverter
{
    public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes) =>
        value is SaveFileFields fields ? fields.Properties : base.GetProperties(context, value, attributes);
}
