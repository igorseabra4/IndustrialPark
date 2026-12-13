using HipHopFile;
using IndustrialPark;
using IndustrialPark.SaveFile;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace IndustrialParkTest;

public class SaveFileValidationTests
{
    [Theory]
    [InlineData("CNTR", -12, 0)]
    [InlineData("CNTR", 4, 4)]
    [InlineData("PLYR", 328, 329)]
    [InlineData("HB01", 401, 400)]
    [InlineData("PREF", 12, 12)]
    [InlineData("ROOM", 3, 3)]
    [InlineData("SVID", 0, 0)]
    [InlineData("SFIL", 1, -1)]
    [InlineData("LEDR", 87, 87)]
    public void RejectsInvalidOrTruncatedSectionExtents(string tag, int size, int used)
    {
        using var writer = new EndianBinaryWriter(Endianness.Little);
        uint id = ((uint)tag[0] << 24) | ((uint)tag[1] << 16) | ((uint)tag[2] << 8) | tag[3];
        writer.Write(id);
        writer.Write(size);
        writer.Write(used);
        writer.Write(new byte[tag == "HB01" ? 400 : 480]);
        var manager = new SaveFileManager();
        if (tag == "HB01")
            Assert.Throws<InvalidDataException>(() => manager.ReadFile(writer.ToArray().Take(412).ToArray(), SaveFileGame.BFBB, Platform.PS2));
        else
            Assert.Throws<InvalidDataException>(() => manager.ReadFile(writer.ToArray(), SaveFileGame.BFBB, Platform.PS2));
    }

    [Theory]
    [InlineData(Endianness.Big, SaveFileGame.BFBB)]
    [InlineData(Endianness.Little, SaveFileGame.BFBB)]
    [InlineData(Endianness.Big, SaveFileGame.Scooby)]
    [InlineData(Endianness.Little, SaveFileGame.Scooby)]
    public void LeaderFullWidthTextAndNoneIconRoundTripWithoutTerminators(Endianness endian, SaveFileGame game)
    {
        var leader = new Section_LEDR(game) { LevelLabel = new string('x', 64), ThumbnailIcon = ThumbIcon.None,
            Unknown4 = 123, UnknownText = new string('y', game == SaveFileGame.Scooby ? 176 : 168) };
        using var writer = new EndianBinaryWriter(endian);
        leader.Write(writer);
        Assert.Equal(268, writer.ToArray().Length);
        using var reader = new EndianBinaryReader(writer.ToArray(), endian);
        reader.ReadUInt32();
        var copy = new Section_LEDR(reader, game);
        Assert.Equal(leader.LevelLabel, copy.LevelLabel);
        Assert.Equal(leader.UnknownText, copy.UnknownText);
        Assert.Equal(ThumbIcon.None, copy.ThumbnailIcon);
        Assert.Equal(game == SaveFileGame.Scooby ? 0 : 123, copy.Unknown4);
        using var again = new EndianBinaryWriter(endian);
        copy.Write(again);
        Assert.Equal(writer.ToArray(), again.ToArray());
    }

    [Fact]
    public void FillerReadsDeclaredTextWithoutScanningFollowingSection()
    {
        using var writer = new EndianBinaryWriter(Endianness.Little);
        new Section_SFIL { UnknownText = "abc", PaddingSize = 0 }.Write(writer);
        new Section_SVID { Version = 123 }.Write(writer);
        var manager = new SaveFileManager();
        manager.ReadFile(writer.ToArray(), SaveFileGame.BFBB, Platform.PS2);
        Assert.Equal("abc", manager.Blocks.OfType<Section_SFIL>().Single().UnknownText);
        Assert.Equal(123, manager.Blocks.OfType<Section_SVID>().Single().Version);
    }

    [Theory]
    [InlineData(SaveFileGame.BFBB)]
    [InlineData(SaveFileGame.Movie)]
    public void CounterClipboardRestoresBufferSizeAndAllowsEdits(SaveFileGame game)
    {
        var counter = new Section_CNTR(game) { SavePlatform = Platform.PS2 };
        counter.Data[5] = 0xA5;
        var copy = JsonConvert.DeserializeObject<Section_CNTR>(JsonConvert.SerializeObject(counter));
        Assert.Equal(counter.Data, copy.Data);
        Assert.Equal(counter.SavePlatform, copy.SavePlatform);
        Assert.Equal(SaveFileSection.CNTR, copy.sectionIdentifier);
        copy.Data = counter.Data.ToArray();
        if (game == SaveFileGame.BFBB)
        {
            copy.LoadFields();
            Assert.NotNull(copy.Fields);
        }
    }

    [Fact]
    public void FailedAtomicReplacementPreservesDestinationAndCleansTemporaryFile()
    {
        string directory = Path.Combine(Path.GetTempPath(), "HansAtomic_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "save");
        byte[] original = { 1, 2, 3, 4 };
        File.WriteAllBytes(path, original);
        var header = new Section_GDAT { Checksum = 123 };
        var manager = new SaveFileManager { Blocks = new List<Block> { header, new Section_ROOM() } };
        try
        {
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.ThrowsAny<IOException>(() => manager.WriteFile(path, SaveFileGame.BFBB, Platform.PS2, out _));
            Assert.Equal(original, File.ReadAllBytes(path));
            Assert.Equal(123u, header.Checksum);
            Assert.Equal(new[] { path }, Directory.GetFiles(directory));
            manager.WriteFile(path, SaveFileGame.BFBB, Platform.PS2, out _);
            Assert.NotEqual(original, File.ReadAllBytes(path));
            Assert.Equal(new[] { path }, Directory.GetFiles(directory));
        }
        finally
        {
            File.Delete(path);
            Directory.Delete(directory);
        }
    }
}
