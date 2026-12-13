using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static IndustrialPark.SaveFile.SaveFileScene;

namespace IndustrialPark.SaveFile;

public class Section_PLYR : Block
{
    private const int dataSize = 0x148;

    [Newtonsoft.Json.JsonIgnore]
    [System.ComponentModel.Description("Edit BFBB player inventory, cutscene flags, and tutorial flags.")]
    public SaveFileFields Fields { get; private set; }

    public void LoadFields() => Fields = CreateFields();

    internal static readonly string[] Levels =
    {
        "Bikini Bottom", "Jellyfish Fields", "Downtown Bikini Bottom", "Goo Lagoon", "Poseidome",
        "Rock Bottom", "Mermalair", "Sand Mountain", "Industrial Park", "Kelp Forest",
        "Flying Dutchman's Graveyard", "SpongeBob's Dream", "Chum Bucket Lab", "Playground", "Start"
    };

    internal SaveFileFields CreateFields()
    {
        if (Data.Length != dataSize)
            throw new InvalidDataException("BFBB PLYR requires a 328-byte buffer.");
        var root = new SaveFileFields("BFBB player state", () => Data, data => Data = data, SavePlatform.Endianness());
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

    public Section_PLYR()
    {
        sectionIdentifier = SaveFileSection.PLYR;            
        _data = new byte[dataSize];
    }

    public Section_PLYR(EndianBinaryReader binaryReader)
    {
        SavePlatform = binaryReader.endianness == Endianness.Big ? HipHopFile.Platform.GameCube : HipHopFile.Platform.PS2;
        sectionIdentifier = SaveFileSection.PLYR;
        long sectionStart = ReadHeader(binaryReader, dataSize);

        _data = binaryReader.ReadBytes(dataSize);
        
        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }
    
    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.PLYR;
        writer.Write(_data);
        bytesUsed = _data.Length;
        blockSize = bytesUsed;
    }
}
