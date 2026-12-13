using System.ComponentModel;

namespace IndustrialPark.SaveFile;

public class Section_PREF_Scooby : Block
{
    public SoundMode SoundMode { get; set; }
    [Description("0 to 1.")]
    public float MusicVolume { get; set; }
    [Description("0 to 1.")]
    public float SfxVolume { get; set; }
    [Description("Unknown function.")]
    public float UnknownFloat3 { get; set; }
    [Description("Unknown function.")]
    public float UnknownFloat4 { get; set; }
    public Rumble Rumble { get; set; }

    public Section_PREF_Scooby()
    {
        sectionIdentifier = SaveFileSection.PREF;
    }

    public Section_PREF_Scooby(EndianBinaryReader binaryReader)
    {
        sectionIdentifier = SaveFileSection.PREF;
        long sectionStart = ReadHeader(binaryReader, 24);

        SoundMode = (SoundMode)binaryReader.ReadInt32();
        MusicVolume = binaryReader.ReadSingle();
        SfxVolume = binaryReader.ReadSingle();
        UnknownFloat3 = binaryReader.ReadSingle();
        UnknownFloat4 = binaryReader.ReadSingle();
        Rumble = (Rumble)binaryReader.ReadInt32();

        binaryReader.BaseStream.Position = blockSize + sectionStart;
    }

    public override void WriteData(EndianBinaryWriter writer)
    {
        sectionIdentifier = SaveFileSection.PREF;
        long start = writer.BaseStream.Position;
        writer.Write((int)SoundMode);
        writer.Write(MusicVolume);
        writer.Write(SfxVolume);
        writer.Write(UnknownFloat3);
        writer.Write(UnknownFloat4);
        writer.Write((int)Rumble);
        bytesUsed = checked((int)(writer.BaseStream.Position - start));
        for (int i = bytesUsed; i < 0x30; i++)
            writer.Write((byte)0xBF);
        blockSize = checked((int)(writer.BaseStream.Position - start));
    }
}
