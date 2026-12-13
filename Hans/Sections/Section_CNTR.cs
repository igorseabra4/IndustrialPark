using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IndustrialPark.SaveFile;

public class Section_CNTR : Block
{
    private readonly int dataSize;

    [Newtonsoft.Json.JsonIgnore]
    [System.ComponentModel.Description("Edit BFBB task counters, seen robot counters, and enabled cheats.")]
    public SaveFileFields Fields { get; private set; }

    public void LoadFields() => Fields = SaveFileFields.Counters(() => Data, data => Data = data, SavePlatform.Endianness());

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
