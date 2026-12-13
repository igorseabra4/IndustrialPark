using System.ComponentModel;

namespace IndustrialPark.SaveFile;

public class Section_PREF_TSSM : Block
{
    public SoundMode SoundMode { get; set; }
    [Description("0 to 1.")]
    public float MusicVolume { get; set; }
    [Description("0 to 1.")]
    public float SfxVolume { get; set; }
    public Rumble Rumble { get; set; }
    [Description("Unknown function.")]
    public int Unknown { get; set; }

    public Section_PREF_TSSM()
    {
        sectionIdentifier = SaveFileSection.PREF;
    }

    public Section_PREF_TSSM(EndianBinaryReader binaryReader)
    {
        sectionIdentifier = SaveFileSection.PREF;
        long sectionStart = ReadHeader(binaryReader, 20);

        SoundMode = (SoundMode)binaryReader.ReadInt32();
        MusicVolume = binaryReader.ReadSingle();
        SfxVolume = binaryReader.ReadSingle();
        Rumble = (Rumble)binaryReader.ReadInt32();
        Unknown = binaryReader.ReadInt32();

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.PREF;
        long start = writer.BaseStream.Position;
        writer.Write((int)SoundMode);
        writer.Write(MusicVolume);
        writer.Write(SfxVolume);
        writer.Write((int)Rumble);
        writer.Write(Unknown);
        bytesUsed = checked((int)(writer.BaseStream.Position - start));
        for (int i = bytesUsed; i < 0x28; i++)
            writer.Write((byte)0xBF);
        blockSize = checked((int)(writer.BaseStream.Position - start));
    }
}
