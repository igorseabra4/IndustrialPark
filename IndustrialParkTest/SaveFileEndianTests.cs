using HipHopFile;
using IndustrialPark;
using IndustrialPark.SaveFile;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace IndustrialParkTest;

public class SaveFileEndianTests
{
    private static byte[] Int32(uint value, Endianness endian)
    {
        byte[] bytes = new byte[4];
        if (endian == Endianness.Big)
            BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        else
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return bytes;
    }

    private static byte[] Frame(string tag, int size, int used, byte[] payload, Endianness endian)
    {
        byte[] id = Encoding.ASCII.GetBytes(tag);
        if (endian == Endianness.Little)
            Array.Reverse(id);
        return id.Concat(Int32((uint)size, endian)).Concat(Int32((uint)used, endian)).Concat(payload).ToArray();
    }

    [Theory]
    [InlineData(Endianness.Big)]
    [InlineData(Endianness.Little)]
    public void SectionWritersMatchGoldenHeadersIntegersFloatsAndPadding(Endianness endian)
    {
        var cases = new List<(Block Block, byte[] Expected)>
        {
            (new Section_GDAT { Checksum = 0xFEDCBA98 }, Frame("GDAT", 1, 0, Int32(0xFEDCBA98, endian), endian)),
            (new Section_SVID { Version = unchecked((int)0x81234567) }, Frame("SVID", 4, 4, Int32(0x81234567, endian), endian)),
            (new Section_ROOM { SceneID = "HB01" }, Frame("ROOM", 12, 4,
                Encoding.ASCII.GetBytes("HB01").Concat(Enumerable.Repeat((byte)0xBF, 8)).ToArray(), endian)),
            (new Section_PREF_BFBB { SoundMode = (SoundMode)2, MusicVolume = 1.5f, SfxVolume = -12.5f, Rumble = (Rumble)1 },
                Frame("PREF", 32, 16, new uint[] { 2, 0x3FC00000, 0xC1480000, 1 }.SelectMany(n => Int32(n, endian))
                    .Concat(Enumerable.Repeat((byte)0xBF, 16)).ToArray(), endian)),
            (new Section_PREF_Scooby { SoundMode = (SoundMode)1, MusicVolume = 0.25f, SfxVolume = -0.5f,
                UnknownFloat3 = 2.5f, UnknownFloat4 = -4f, Rumble = (Rumble)1 },
                Frame("PREF", 48, 24, new uint[] { 1, 0x3E800000, 0xBF000000, 0x40200000, 0xC0800000, 1 }
                    .SelectMany(n => Int32(n, endian)).Concat(Enumerable.Repeat((byte)0xBF, 24)).ToArray(), endian)),
            (new Section_PREF_TSSM { SoundMode = (SoundMode)2, MusicVolume = -0.5f, SfxVolume = 0.25f,
                Rumble = (Rumble)1, Unknown = unchecked((int)0xDEADBEEF) },
                Frame("PREF", 40, 20, new uint[] { 2, 0xBF000000, 0x3E800000, 1, 0xDEADBEEF }
                    .SelectMany(n => Int32(n, endian)).Concat(Enumerable.Repeat((byte)0xBF, 20)).ToArray(), endian))
        };
        foreach (var item in cases)
        {
            using var writer = new EndianBinaryWriter(endian);
            writer.Write(new byte[5]);
            item.Block.Write(writer);
            Assert.Equal(item.Expected, writer.ToArray().Skip(5));
            Assert.Equal(5 + item.Expected.Length, writer.BaseStream.Position);
        }
        using var reader = new EndianBinaryReader(cases[3].Expected, endian);
        reader.ReadUInt32();
        var pref = new Section_PREF_BFBB(reader);
        Assert.Equal(1.5f, pref.MusicVolume);
        Assert.Equal(-12.5f, pref.SfxVolume);
        Assert.Equal((SoundMode)2, pref.SoundMode);
        Assert.True(reader.EndOfStream);
    }

    [Theory]
    [InlineData(Endianness.Big, false)]
    [InlineData(Endianness.Little, false)]
    [InlineData(Endianness.Big, true)]
    [InlineData(Endianness.Little, true)]
    public void LeaderAndFillerKeepTheirTextNumericAndPaddingLayout(Endianness endian, bool scooby)
    {
        var leader = new Section_LEDR(scooby ? SaveFileGame.Scooby : SaveFileGame.BFBB)
        {
            LevelLabel = "Test", GameProgress = 73, Unknown1 = -2, Unknown2 = 0x12345678,
            Unknown3 = -4, Unknown4 = 0x23456789, UnknownText = "abc",
            ThumbnailIcon = scooby ? ThumbIcon.None : ThumbIcon.JellyfishFields
        };
        byte[] text = Encoding.ASCII.GetBytes("Test").Concat(new byte[60]).ToArray();
        byte[] numbers = new uint[] { 73, 0xFFFFFFFE, 0x12345678, 0xFFFFFFFC }.SelectMany(n => Int32(n, endian)).ToArray();
        byte[] icon = scooby ? Array.Empty<byte>() : new byte[] { 1, 0, 0, 0 };
        byte[] used = text.Concat(numbers).Concat(icon).Concat(scooby ? Array.Empty<byte>() : Int32(0x23456789, endian)).Concat(Encoding.ASCII.GetBytes("abc")).ToArray();
        byte[] payload = used.Concat(Enumerable.Repeat((byte)0xBF, 256 - used.Length)).ToArray();
        using var writer = new EndianBinaryWriter(endian);
        leader.Write(writer);
        Assert.Equal(Frame("LEDR", 256, used.Length, payload, endian), writer.ToArray());
        using (var reader = new EndianBinaryReader(writer.ToArray(), endian))
        {
            reader.ReadUInt32();
            var reloaded = new Section_LEDR(reader, scooby ? SaveFileGame.Scooby : SaveFileGame.BFBB);
            Assert.Equal(leader.LevelLabel, reloaded.LevelLabel);
            Assert.Equal(leader.Unknown1, reloaded.Unknown1);
            Assert.Equal(scooby ? 0 : leader.Unknown4, reloaded.Unknown4);
            Assert.Equal(leader.UnknownText, reloaded.UnknownText);
            using var again = new EndianBinaryWriter(endian);
            reloaded.Write(again);
            Assert.Equal(writer.ToArray(), again.ToArray());
        }
        using var filler = new EndianBinaryWriter(endian);
        new Section_SFIL { UnknownText = "abc", PaddingSize = 12 }.Write(filler);
        Assert.Equal(Frame("SFIL", 12, 3, Encoding.ASCII.GetBytes("abc")
            .Concat(Enumerable.Repeat((byte)0xBF, 9)).ToArray(), endian), filler.ToArray());
    }

    [Theory]
    [InlineData(Platform.GameCube, SaveFileGame.BFBB)]
    [InlineData(Platform.GameCube, SaveFileGame.Movie)]
    [InlineData(Platform.GameCube, SaveFileGame.Incredibles)]
    [InlineData(Platform.GameCube, SaveFileGame.Scooby)]
    [InlineData(Platform.PS2, SaveFileGame.BFBB)]
    [InlineData(Platform.PS2, SaveFileGame.Movie)]
    [InlineData(Platform.PS2, SaveFileGame.Incredibles)]
    [InlineData(Platform.PS2, SaveFileGame.Scooby)]
    [InlineData(Platform.Xbox, SaveFileGame.BFBB)]
    [InlineData(Platform.Xbox, SaveFileGame.Movie)]
    [InlineData(Platform.Xbox, SaveFileGame.Incredibles)]
    [InlineData(Platform.Xbox, SaveFileGame.Scooby)]
    public void FullSaveRoundTripsAcrossPlatformsAndGames(Platform platform, SaveFileGame game)
    {
        var manager = new SaveFileManager { Blocks = new List<Block>
        {
            new Section_GDAT { Checksum = 0x89ABCDEF },
            new Section_SVID { Version = 0x12345678 },
            new Section_ROOM { SceneID = "JF01" },
            new Section_PLYR { Data = Enumerable.Range(0, 328).Select(i => (byte)i).ToArray() },
            new Section_Scene { SceneID = "JF01", Data = Enumerable.Range(0, 400).Select(i => (byte)(255 - i % 256)).ToArray() }
        } };
        if (game != SaveFileGame.Scooby)
            manager.Blocks.Add(new Section_CNTR(game));
        Block pref = game == SaveFileGame.BFBB ? new Section_PREF_BFBB { MusicVolume = 0.25f, SfxVolume = -0.5f } :
            game == SaveFileGame.Scooby ? new Section_PREF_Scooby { MusicVolume = 0.25f, SfxVolume = -0.5f } :
            new Section_PREF_TSSM { MusicVolume = 0.25f, SfxVolume = -0.5f };
        manager.Blocks.Add(pref);
        manager.Blocks.Add(new Section_SFIL { UnknownText = "RyanNeil", PaddingSize = 32 });
        foreach (var block in manager.Blocks)
            block.SavePlatform = platform;
        string path = Path.Combine(Path.GetTempPath(), "HansEndian_" + Guid.NewGuid().ToString("N") + ".dat");
        try
        {
            manager.WriteFile(path, game, platform, out _);
            byte[] raw = File.ReadAllBytes(path);
            var endian = platform == Platform.GameCube ? Endianness.Big : Endianness.Little;
            int size = endian == Endianness.Big ? BinaryPrimitives.ReadInt32BigEndian(raw.AsSpan(8)) : BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(8));
            Assert.Equal(platform == Platform.GameCube ? "GDAT" : "TADG", Encoding.ASCII.GetString(raw, 0, 4));
            byte[] prefix = platform == Platform.GameCube ? new byte[manager.gciDataSize(game)] : Array.Empty<byte>();
            byte[] footer = platform == Platform.Xbox ? Enumerable.Repeat((byte)0xED, 20).ToArray() : Array.Empty<byte>();
            byte[] file = prefix.Concat(raw).Concat(footer).ToArray();
            var reloaded = new SaveFileManager();
            using var reader = new EndianBinaryReader(file, endian);
            reloaded.ReadFile(reader, game, platform);
            Assert.True(reader.BaseStream.CanRead);
            Assert.Equal(manager.Blocks.Select(b => b.sectionIdentifier), reloaded.Blocks.Select(b => b.sectionIdentifier));
            Assert.Equal(manager.Blocks.OfType<Section_PLYR>().Single().Data, reloaded.Blocks.OfType<Section_PLYR>().Single().Data);
            Assert.Equal(manager.Blocks.OfType<Section_Scene>().Single().Data, reloaded.Blocks.OfType<Section_Scene>().Single().Data);
            Assert.Equal("JF01", reloaded.Blocks.OfType<Section_ROOM>().Single().SceneID);
            Assert.Equal(0x12345678, reloaded.Blocks.OfType<Section_SVID>().Single().Version);
            reloaded.WriteFile(path, game, platform, out string comment);
            Assert.Null(comment);
            Assert.Equal(file, File.ReadAllBytes(path));
            Assert.Equal(16 + 16 + 24 + 340 + 412 + (game == SaveFileGame.Scooby ? 0 : game == SaveFileGame.BFBB ? 492 : 412) +
                (game == SaveFileGame.BFBB ? 44 : game == SaveFileGame.Scooby ? 60 : 52) + 44, size);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void InterleavedEndianOperationsDoNotAffectOtherReadersOrWriters()
    {
        using var big = new EndianBinaryReader(Frame("SVID", 4, 4, Int32(0x12345678, Endianness.Big), Endianness.Big), Endianness.Big);
        big.ReadUInt32();
        using var little = new EndianBinaryReader(Frame("SVID", 4, 4, Int32(0xFEDCBA98, Endianness.Little), Endianness.Little), Endianness.Little);
        little.ReadUInt32();
        var version = new Section_SVID(big);
        var other = new Section_SVID(little);
        Assert.Equal(0x12345678, version.Version);
        Assert.Equal(unchecked((int)0xFEDCBA98), other.Version);
        using var bigWriter = new EndianBinaryWriter(Endianness.Big);
        using var littleWriter = new EndianBinaryWriter(Endianness.Little);
        version.Write(bigWriter);
        other.Write(littleWriter);
        version.Write(bigWriter);
        var expected = Frame("SVID", 4, 4, Int32(0x12345678, Endianness.Big), Endianness.Big);
        Assert.Equal(expected.Concat(expected), bigWriter.ToArray());
        Assert.Equal(Frame("SVID", 4, 4, Int32(0xFEDCBA98, Endianness.Little), Endianness.Little), littleWriter.ToArray());
    }
}
