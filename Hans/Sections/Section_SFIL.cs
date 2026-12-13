using System.ComponentModel;

namespace IndustrialPark.SaveFile;

public class Section_SFIL : Block
{
    [Description("Unknown function.")]
    public string UnknownText { get; set; }
    [Description("Amount of bytes padding the end of the section. Recommended to leave untouched.")]
    public int PaddingSize
    {
        get => blockSize - bytesUsed;
        set => blockSize = value + bytesUsed;
    }

    public Section_SFIL()
    {
        sectionIdentifier = SaveFileSection.SFIL;
        UnknownText = "RyanNeil";
    }

    public Section_SFIL(EndianBinaryReader binaryReader)
    {
        sectionIdentifier = SaveFileSection.SFIL;
        long sectionStart = ReadHeader(binaryReader, 0);
        UnknownText = new string(System.Array.ConvertAll(binaryReader.ReadBytes(bytesUsed), b => (char)b));

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.SFIL;
        long start = writer.BaseStream.Position;
        foreach (char c in UnknownText)
            writer.Write((byte)c);
        bytesUsed = checked((int)(writer.BaseStream.Position - start));
        for (int i = bytesUsed; i < blockSize; i++)
            writer.Write((byte)0xBF);
        blockSize = checked((int)(writer.BaseStream.Position - start));
    }
}
