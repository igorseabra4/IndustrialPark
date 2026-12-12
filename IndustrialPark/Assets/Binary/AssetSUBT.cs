using HipHopFile;
using System.Buffers.Binary;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;
using System.Linq;
using System.Text;

namespace IndustrialPark.Assets;

public class SubtitleLine : GenericAssetDataContainer
{
    public AssetSingle StartTime { get; set; }
    public AssetSingle StopTime { get; set; }
    public string Text { get; set; } = "";

    public SubtitleLine() { }

    public SubtitleLine(EndianBinaryReader reader)
        : this(reader, reader.BaseStream.Position + 12, null) { }

    internal SubtitleLine(EndianBinaryReader reader, long stringTableStart, int? stringTableLength)
    {
        StartTime = reader.ReadSingle();
        StopTime = reader.ReadSingle();
        uint offset = reader.ReadUInt32();

        reader.BaseStream.Position = stringTableStart + offset;

        var text = new StringBuilder();
        long remaining = stringTableLength.HasValue ? stringTableLength.Value - (long)offset : long.MaxValue;
        while (remaining-- > 0)
        {
            byte value = reader.ReadByte();
            if (value == 0)
            {
                Text = text.ToString();
                return;
            }
            if (value > 0x7F)
                throw new InvalidDataException("Subtitle text contains a non-ASCII byte.");
            text.Append((char)value);
        }
        throw new InvalidDataException("Subtitle string is not null-terminated.");
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        WriteRecord(writer, 0);
        WriteText(writer);
    }

    internal void WriteRecord(EndianBinaryWriter writer, uint offset)
    {
        writer.Write(StartTime);
        writer.Write(StopTime);
        writer.Write(offset);
    }

    internal void WriteText(EndianBinaryWriter writer)
    {
        foreach (char character in Text)
            writer.Write((byte)character);
        writer.Write((byte)0);
    }

    public override string ToString() => Text;
}

public class AssetSUBT : BaseAsset
{
    public override string AssetInfo => ItemsString(Lines.Length, "line");

    [Category("Subtitles"), Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    public SubtitleLine[] Lines { get; set; }

    public AssetSUBT(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR, reader)
    {
        reader.endianness = Endianness.Little;

        if (AHDR.Platform.Endianness() == Endianness.Big)
            BaseFlags = BinaryPrimitives.ReverseEndianness(BaseFlags);

        int count = reader.ReadUInt16();
        int stringTableLength = reader.ReadUInt16();

        long headerTableStart = reader.BaseStream.Position;
        long stringTableStart = reader.BaseStream.Position + count * 12L;

        Lines = new SubtitleLine[count];
        for (int i = 0; i < Lines.Length; i++)
        {
            reader.BaseStream.Position = headerTableStart + i * 12L;
            Lines[i] = new SubtitleLine(reader, stringTableStart, stringTableLength);
        }
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        writer.endianness = Endianness.Little;

        ushort stringTableLength = (ushort)Lines.Sum(line => line.Text.Length + 1);

        base.Serialize(writer);
        writer.Write((ushort)Lines.Length);
        writer.Write(stringTableLength);
        uint offset = 0;
        foreach (var line in Lines)
        {
            line.WriteRecord(writer, offset);
            offset += (uint)line.Text.Length + 1;
        }
        foreach (var line in Lines)
            line.WriteText(writer);
        SerializeLinks(writer);
    }
}
