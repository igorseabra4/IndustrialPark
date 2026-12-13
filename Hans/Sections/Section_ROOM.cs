using System;
using System.ComponentModel;
using System.IO;

namespace IndustrialPark.SaveFile;

public class Section_ROOM : Block
{
    private string sceneID;
    [Description("Level to load game in. Must have 4 characters.")]
    public string SceneID
    {
        get => sceneID;
        set
        {
            if (value.Length == 4)
                sceneID = value;
            else
                throw new InvalidDataException("Scene ID must have 4 characters");
        }
    }

    public Section_ROOM()
    {
        sectionIdentifier = SaveFileSection.ROOM;
        SceneID = "AA00";
    }

    public Section_ROOM(EndianBinaryReader binaryReader)
    {
        sectionIdentifier = SaveFileSection.ROOM;
        long sectionStart = ReadHeader(binaryReader, 4);

        SceneID = System.Text.Encoding.ASCII.GetString(binaryReader.ReadBytes(4));

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.ROOM;
        foreach (char c in SceneID)
            writer.Write((byte)c);
        bytesUsed = SceneID.Length;
        for (int i = bytesUsed; i < 0x0C; i++)
            writer.Write((byte)0xBF);
        blockSize = Math.Max(bytesUsed, 0x0C);
    }
}
