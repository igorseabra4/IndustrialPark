using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;

namespace IndustrialPark.SaveFile;

public class Section_Scene : Block
{
    private const int dataSize = 0x190;

    [Description("Scene this entry refers to. Must have 4 characters.")]
    public string SceneID
    { 
        get => sceneSectionIdentifier; 
        set
        {
            if (value.Length == 4)
            {
                sceneSectionIdentifier = value;
                Instances = null;
            }
            else
                throw new InvalidDataException("Scene ID must have 4 characters");
        }
    }

    private byte[] _data;
    public byte[] Data
    {
        get => _data;
        set
        {
            if (value.Length == dataSize)
            {
                _data = value;
                Instances = null;
            }
            else
                throw new InvalidDataException($"Data must be {dataSize} bytes long");
        }
    }

    [Newtonsoft.Json.JsonIgnore]
    [Description("Edit persistent asset fields. Requires a BFBB game files folder with matching asset layouts.")]
    public SceneInstances Instances { get; private set; }

    public void LoadInstances(string gameFolder)
    {
        ClearInstances();
        Instances = new SceneInstances(this, gameFolder);
    }

    public void ClearInstances() => Instances = null;

    internal void SetInstanceData(SceneInstances instances, byte[] data)
    {
        Data = data;
        Instances = instances;
    }

    public Section_Scene()
    {
        sectionIdentifier = SaveFileSection.Scene;
        sceneSectionIdentifier = "AA00";
        _data = new byte[dataSize];
    }

    public Section_Scene(EndianBinaryReader binaryReader, string sceneID)
    {
        SavePlatform = binaryReader.endianness == Endianness.Big ? HipHopFile.Platform.GameCube : HipHopFile.Platform.PS2;
        sectionIdentifier = SaveFileSection.Scene;
        long sectionStart = ReadHeader(binaryReader, dataSize);

        sceneSectionIdentifier = sceneID;
        _data = binaryReader.ReadBytes(dataSize);
        if (_data.Length != dataSize)
            throw new EndOfStreamException($"Scene {sceneID} has a truncated room buffer.");

        binaryReader.BaseStream.Position = sectionStart + blockSize;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.Scene;
        writer.Write(_data);
        bytesUsed = _data.Length;
        blockSize = bytesUsed;
    }
}
