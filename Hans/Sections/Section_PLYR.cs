using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IndustrialPark.SaveFile;

public class Section_PLYR : Block
{
    private const int dataSize = 0x148;

    [Newtonsoft.Json.JsonIgnore]
    [System.ComponentModel.Description("Edit BFBB player inventory, cutscene flags, and tutorial flags.")]
    public SaveFileFields Fields { get; private set; }

    public void LoadFields() => Fields = SaveFileFields.Player(() => Data, data => Data = data, SavePlatform.Endianness());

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
