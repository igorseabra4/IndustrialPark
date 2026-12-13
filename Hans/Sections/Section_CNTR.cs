using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static IndustrialPark.SaveFile.SaveFileScene;

namespace IndustrialPark.SaveFile;

public class Section_CNTR : Block
{
    private readonly int dataSize;

    [Newtonsoft.Json.JsonIgnore]
    [System.ComponentModel.Description("Edit BFBB task counters, seen robot counters, and enabled cheats.")]
    public SaveFileFields Fields { get; private set; }

    public void LoadFields() => Fields = CreateFields();

    internal SaveFileFields CreateFields()
    {
        if (Data.Length != 0x1E0)
            throw new InvalidDataException("BFBB CNTR requires a 480-byte buffer.");
        var endian = SavePlatform.Endianness();
        var root = new SaveFileFields("BFBB global counters", () => Data, data => Data = data, endian);
        int offset = 0;
        root.Field("Saved", DataType.Bit1, ref offset, "When zero, zSceneLoad ignores this block's other fields.");
        var portals = root.Group("Portal task counters");
        for (int world = 0; world < 15; world++)
        {
            string name = world == 13 ? "Patrick" : world == 14 ? "Mr. Krabs" : Section_PLYR.Levels[world];
            var group = portals.Group(name);
            int count = world == 4 || world == 8 ? 1 : world == 12 ? 2 : 8;
            for (int task = 1; task <= count; task++)
                group.Field($"Task {task:D2}", DataType.S16, ref offset, "Portal/spatula task counter");
        }
        var robots = root.Group("Robot counters");
        for (int i = 1; i <= 15; i++)
            robots.Field($"HB09 ROBOT COUNTER {i:D2}", DataType.S16, ref offset, Section_PLYR.Levels[i - 1]);
        root.Field("REMINDER_SOCK_CNTR", DataType.S16, ref offset);
        var cheats = root.Group("Cheats");
        root.AddConversionField("Saved cheat word", DataType.U32, offset);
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

    private byte[] _data;
    public byte[] Data
    {
        get => _data;
        set
        {
            if (value.Length == dataSize)
                _data = value;
            else
                throw new InvalidDataException($"Data must be {dataSize} bytes long");
        }
    }

    [Newtonsoft.Json.JsonConstructor]
    public Section_CNTR(byte[] data)
    {
        if (data == null || (data.Length != 0x1E0 && data.Length != 0x190))
            throw new InvalidDataException("CNTR requires a 480-byte BFBB or 400-byte buffer.");
        dataSize = data.Length;
        sectionIdentifier = SaveFileSection.CNTR;
        _data = data.ToArray();
    }

    public Section_CNTR(SaveFileGame game)
    {
        if (game == SaveFileGame.BFBB)
            dataSize = 0x1E0;
        else if (game != SaveFileGame.Scooby)
            dataSize = 0x190;
        else
            throw new Exception("Cannot create CNTR block for Scooby.");

        sectionIdentifier = SaveFileSection.CNTR;
        _data = new byte[dataSize];
    }

    public Section_CNTR(EndianBinaryReader binaryReader, SaveFileGame game)
    {
        SavePlatform = binaryReader.endianness == Endianness.Big ? HipHopFile.Platform.GameCube : HipHopFile.Platform.PS2;
        if (game == SaveFileGame.BFBB)
            dataSize = 0x1E0;
        else if (game != SaveFileGame.Scooby)
            dataSize = 0x190;
        else
            throw new Exception("Cannot create CNTR block for Scooby.");

        sectionIdentifier = SaveFileSection.CNTR;
        long sectionStart = ReadHeader(binaryReader, dataSize);

        _data = binaryReader.ReadBytes(dataSize);

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.CNTR;
        writer.Write(_data);
        bytesUsed = _data.Length;
        blockSize = bytesUsed;
    }
}
