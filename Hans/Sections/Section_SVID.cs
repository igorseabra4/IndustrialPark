using System.ComponentModel;

namespace IndustrialPark.SaveFile;

public class Section_SVID : Block
{
    [Description("Unknown function.")]
    public int Version { get; set; }

    public Section_SVID()
    {
        sectionIdentifier = SaveFileSection.SVID;
    }

    public Section_SVID(EndianBinaryReader binaryReader)
    {
        sectionIdentifier = SaveFileSection.SVID;
        long sectionStart = ReadHeader(binaryReader, 4);

        Version = binaryReader.ReadInt32();

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.SVID;
        writer.Write(Version);
        bytesUsed = sizeof(int);
        blockSize = bytesUsed;
    }
}
