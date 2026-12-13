using System.ComponentModel;

namespace IndustrialPark.SaveFile;

public abstract class Block
{
    [Browsable(false)]
    public SaveFileSection sectionIdentifier { get; protected set; }
    protected int blockSize;
    protected int bytesUsed;

    [Browsable(false)]
    public HipHopFile.Platform SavePlatform { get; set; } = HipHopFile.Platform.GameCube;

    protected string sceneSectionIdentifier;
    
    public void Write(EndianBinaryWriter writer)
    {
        long start = writer.BaseStream.Position;
        writer.Write(new byte[12]);
        WriteData(writer);
        long end = writer.BaseStream.Position;

        string identifier = sectionIdentifier == SaveFileSection.Scene ? sceneSectionIdentifier : sectionIdentifier.ToString();
        uint tag = ((uint)identifier[0] << 24) | ((uint)identifier[1] << 16) | ((uint)identifier[2] << 8) | identifier[3];
        writer.BaseStream.Position = start;
        writer.Write(tag);
        writer.Write(blockSize);
        writer.Write(bytesUsed);
        writer.BaseStream.Position = end;
    }

    protected long ReadHeader(EndianBinaryReader reader, int minimumUsed)
    {
        blockSize = reader.ReadInt32();
        bytesUsed = reader.ReadInt32();
        long start = reader.BaseStream.Position;
        if (blockSize < 0 || bytesUsed < minimumUsed || bytesUsed > blockSize || blockSize > reader.BaseStream.Length - start)
            throw new System.IO.InvalidDataException($"Invalid {sectionIdentifier} section: size {blockSize}, used {bytesUsed}, minimum {minimumUsed}.");
        return start;
    }

    public abstract void WriteData(EndianBinaryWriter writer);
}
