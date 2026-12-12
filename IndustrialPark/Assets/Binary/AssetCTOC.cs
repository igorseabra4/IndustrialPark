using HipHopFile;
using System;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;
using System.Linq;

namespace IndustrialPark.Assets;

public class CutsceneTocData : GenericAssetDataContainer
{
    public uint DataType { get; set; }
    public AssetID AssetID { get; set; }
    public uint ChunkSize { get; set; }
    public uint FileOffset { get; set; }

    public CutsceneTocData(EndianBinaryReader reader)
    {
        DataType = reader.ReadUInt32();
        AssetID = reader.ReadUInt32();
        ChunkSize = reader.ReadUInt32();
        FileOffset = reader.ReadUInt32();
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        writer.Write(DataType);
        writer.Write(AssetID);
        writer.Write(ChunkSize);
        writer.Write(FileOffset);
    }
}

public class CutsceneTocEntry : GenericAssetDataContainer
{
    private readonly int fixedHeaderSize;
    private readonly int audioTrackCount;

    public uint Magic { get; set; }
    public AssetID AssetID { get; set; }
    public uint MaxModel { get; set; }
    public uint MaxBufferEven { get; set; }
    public uint MaxBufferOdd { get; set; }
    public uint VisibilityCount { get; set; }
    public uint Padding { get; set; }

    [Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    [AssetPropertyCollectionOptions(allowAdd: false, allowRemove: false, allowCopy: false, allowReorder: false)]
    public CutsceneAudioTrackV1[] AudioTracks { get; set; }
    [Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    [AssetPropertyCollectionOptions(allowAdd: false, allowRemove: false, allowCopy: false, allowReorder: false)]
    public CutsceneTocData[] Data { get; set; }
    public uint[] TimeChunkOffsets { get; set; }
    public int[] Visibility { get; set; }
    [Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    [AssetPropertyCollectionOptions(allowAdd: false, allowRemove: false, allowCopy: false, allowReorder: false)]
    public CutsceneBreak[] Breaks { get; set; }

    public CutsceneTocEntry(EndianBinaryReader reader, long assetEnd)
    {
        long start = reader.BaseStream.Position;
        reader.RequireBytes(assetEnd, 48);
        Magic = reader.ReadUInt32();
        AssetID = reader.ReadUInt32();
        int dataCount = reader.ReadCount();
        int timeCount = reader.ReadCount();
        MaxModel = reader.ReadUInt32();
        MaxBufferEven = reader.ReadUInt32();
        MaxBufferOdd = reader.ReadUInt32();
        uint headerSize = reader.ReadUInt32();
        VisibilityCount = reader.ReadUInt32();
        int visibilitySize = reader.ReadCount();
        int breakCount = reader.ReadCount();
        Padding = reader.ReadUInt32();

        long variableSize = dataCount * 16L + ((long)timeCount + 1) * 4 +
                            visibilitySize * 4L + breakCount * 8L;
        long fixedSize = headerSize - variableSize;
        if ((fixedSize != 0x50 && fixedSize != 0x830 && fixedSize != 0x1030) || headerSize > assetEnd - start)
            throw new InvalidDataException("Invalid cutscene table entry size.");
        fixedHeaderSize = (int)fixedSize;
        audioTrackCount = fixedHeaderSize == 0x50 ? 1 : 32;
        int soundStringLength = fixedHeaderSize == 0x830 ? 28 : 60;

        AudioTracks = new CutsceneAudioTrackV1[audioTrackCount];
        for (int i = 0; i < AudioTracks.Length; i++)
            AudioTracks[i] = fixedHeaderSize == 0x50
                ? new CutsceneAudioTrackV1(reader)
                : new CutsceneAudioTrackV2(reader, soundStringLength);
        Data = new CutsceneTocData[dataCount];
        for (int i = 0; i < Data.Length; i++)
            Data[i] = new CutsceneTocData(reader);
        TimeChunkOffsets = new uint[checked(timeCount + 1)];
        for (int i = 0; i < TimeChunkOffsets.Length; i++)
            TimeChunkOffsets[i] = reader.ReadUInt32();
        Visibility = new int[visibilitySize];
        for (int i = 0; i < Visibility.Length; i++)
            Visibility[i] = reader.ReadInt32();
        Breaks = new CutsceneBreak[breakCount];
        for (int i = 0; i < Breaks.Length; i++)
            Breaks[i] = new CutsceneBreak(reader);
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        if (AudioTracks.Length != audioTrackCount || TimeChunkOffsets.Length == 0 ||
            AudioTracks.Any(track => track == null ||
                (fixedHeaderSize == 0x50 ? track.GetType() != typeof(CutsceneAudioTrackV1) : track is not CutsceneAudioTrackV2)))
            throw new InvalidDataException($"A cutscene table entry requires {audioTrackCount} audio tracks of the original format and a final time offset.");

        uint headerSize = checked((uint)(fixedHeaderSize + Data.Length * 16L +
            TimeChunkOffsets.Length * 4L + Visibility.Length * 4L + Breaks.Length * 8L));
        writer.Write(Magic);
        writer.Write(AssetID);
        writer.Write(Data.Length);
        writer.Write(TimeChunkOffsets.Length - 1);
        writer.Write(MaxModel);
        writer.Write(MaxBufferEven);
        writer.Write(MaxBufferOdd);
        writer.Write(headerSize);
        writer.Write(VisibilityCount);
        writer.Write(Visibility.Length);
        writer.Write(Breaks.Length);
        writer.Write(Padding);
        foreach (var track in AudioTracks) track.Serialize(writer);
        foreach (var item in Data) item.Serialize(writer);
        foreach (uint offset in TimeChunkOffsets) writer.Write(offset);
        foreach (int value in Visibility) writer.Write(value);
        foreach (var item in Breaks) item.Serialize(writer);
    }

    public override string ToString() => AssetID.ToString();
}

public class AssetCTOC : Asset
{
    [Category("Cutscene Table Of Contents"), Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    [AssetPropertyCollectionOptions(allowAdd: false, allowRemove: false, allowCopy: false, allowReorder: false)]
    public CutsceneTocEntry[] Entries { get; set; }

    public override string AssetInfo => $"{Entries.Length} cutscenes";
    public override bool HasReference(uint assetID) => Entries.Any(entry =>
        entry.AssetID.Equals(assetID) ||
        entry.Data.Any(data => data.AssetID.Equals(assetID)) ||
        entry.AudioTracks.OfType<CutsceneAudioTrackV2>().Any(track =>
            track.SoundLeftID.Equals(assetID) || track.SoundRightID.Equals(assetID)));

    public AssetCTOC(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR)
    {
        if (game == Game.Scooby)
            reader.endianness = Endianness.Little;
        long end = reader.BaseStream.Position + AHDR.data.Length;
        reader.RequireBytes(end, sizeof(int));
        int count = reader.ReadCount();
        if (count > (end - reader.BaseStream.Position) / 0x54)
            throw new InvalidDataException("Invalid cutscene table entry count.");
        Entries = new CutsceneTocEntry[count];
        for (int i = 0; i < count; i++)
            Entries[i] = new CutsceneTocEntry(reader, end);
        if (reader.BaseStream.Position != end)
            throw new InvalidDataException("Unexpected data after cutscene table entries.");
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        if (game == Game.Scooby)
            writer.endianness = Endianness.Little;
        writer.Write(Entries.Length);
        foreach (var entry in Entries)
            entry.Serialize(writer);
    }
}
