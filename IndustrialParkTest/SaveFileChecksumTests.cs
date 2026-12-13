using HipHopFile;
using IndustrialPark.SaveFile;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace IndustrialParkTest;

public class SaveFileChecksumTests : IDisposable
{
    private const int GciSize = 0x6040;
    private const int GameDataSize = 452;
    private readonly string directory = Path.Combine(Path.GetTempPath(), "HansChecksumTests_" + Guid.NewGuid().ToString("N"));

    public SaveFileChecksumTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, true);

    [Theory]
    [InlineData("", 0xFFFFFFFFu)]
    [InlineData("123456789", 0x0376E6E7u)]
    public void MatchesCrc32Mpeg2CheckValues(string text, uint expected)
    {
        Assert.Equal(expected, Section_GDAT.CalculateChecksum(Encoding.ASCII.GetBytes(text)));
    }

    private static byte[] OriginalSave()
    {
        var data = new byte[GciSize + 0xE000];
        Array.Fill(data, (byte)0xA5, 0, GciSize);
        var header = data.AsSpan(GciSize, 16);
        Encoding.ASCII.GetBytes("GDAT").CopyTo(header);
        BinaryPrimitives.WriteInt32BigEndian(header.Slice(4), 1);
        BinaryPrimitives.WriteInt32BigEndian(header.Slice(8), GameDataSize);
        BinaryPrimitives.WriteUInt32BigEndian(header.Slice(12), 0xA2F73A74u);
        var room = data.AsSpan(GciSize + 16, 24);
        Encoding.ASCII.GetBytes("ROOM").CopyTo(room);
        BinaryPrimitives.WriteInt32BigEndian(room.Slice(4), 12);
        BinaryPrimitives.WriteInt32BigEndian(room.Slice(8), 4);
        Encoding.ASCII.GetBytes("HB01").CopyTo(room.Slice(12));
        room.Slice(16).Fill(0xBF);
        var scene = data.AsSpan(GciSize + 40, 412);
        Encoding.ASCII.GetBytes("HB01").CopyTo(scene);
        BinaryPrimitives.WriteInt32BigEndian(scene.Slice(4), 400);
        BinaryPrimitives.WriteInt32BigEndian(scene.Slice(8), 400);
        for (int i = 0; i < 400; i++)
            scene[12 + i] = (byte)((i * 37 + 11) & 255);
        // The first padding word terminates the parser; the rest is outside GDAT's recorded size.
        Array.Fill(data, (byte)0xD7, GciSize + GameDataSize + 4, 0xE000 - GameDataSize - 4);
        return data;
    }

    [Theory]
    [InlineData(false, 0xA2F73A74u)]
    [InlineData(true, 0x3B0B0F30u)]
    public void SavingReplacesChecksumWithGoldenValueForFinalSerializedPayload(bool edit, uint expected)
    {
        byte[] original = OriginalSave();
        var manager = new SaveFileManager();
        manager.ReadFile(original, SaveFileGame.BFBB, Platform.GameCube);
        var gdat = manager.Blocks.OfType<Section_GDAT>().Single();
        Assert.Equal(0xA2F73A74u, unchecked((uint)gdat.Checksum));
        gdat.Checksum = 0;
        if (edit)
            manager.Blocks.OfType<Section_Scene>().Single().Data[137] ^= 0x20;
        string path = Path.Combine(directory, "saved.gci");

        manager.WriteFile(path, SaveFileGame.BFBB, Platform.GameCube, out string comment);

        byte[] saved = File.ReadAllBytes(path);
        Assert.Null(comment);
        Assert.Equal(GciSize + 0xE000, saved.Length);
        Assert.Equal(original.Take(GciSize), saved.Take(GciSize));
        Assert.Equal(GameDataSize, BinaryPrimitives.ReadInt32BigEndian(saved.AsSpan(GciSize + 8)));
        Assert.Equal(expected, BinaryPrimitives.ReadUInt32BigEndian(saved.AsSpan(GciSize + 12)));
        Assert.Equal(expected, unchecked((uint)gdat.Checksum));
        byte[] expectedPayload = original.Skip(GciSize + 16).Take(GameDataSize - 16).ToArray();
        if (edit)
            expectedPayload[36 + 137] ^= 0x20;
        Assert.Equal(expectedPayload, saved.Skip(GciSize + 16).Take(GameDataSize - 16));
        Assert.All(saved.Skip(GciSize + GameDataSize), b => Assert.Equal((byte)0, b));
        var reloaded = new SaveFileManager();
        reloaded.ReadFile(saved, SaveFileGame.BFBB, Platform.GameCube);
        Assert.Equal(gdat.Checksum, reloaded.Blocks.OfType<Section_GDAT>().Single().Checksum);
        Assert.Equal(manager.Blocks.OfType<Section_Scene>().Single().Data, reloaded.Blocks.OfType<Section_Scene>().Single().Data);

        gdat.Checksum = 123;
        manager.WriteFile(path, SaveFileGame.BFBB, Platform.GameCube, out _);
        Assert.Equal(saved, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData(Platform.GameCube, 0)]
    [InlineData(Platform.GameCube, 1)]
    [InlineData(Platform.GameCube, 2)]
    [InlineData(Platform.PS2, 0)]
    [InlineData(Platform.PS2, 1)]
    [InlineData(Platform.PS2, 2)]
    public void InvalidGdatLayoutDoesNotOverwriteDestination(Platform platform, int layout)
    {
        var manager = new SaveFileManager { Blocks = new List<Block> { new Section_ROOM() } };
        if (layout == 1)
            manager.Blocks.Add(new Section_GDAT());
        if (layout == 2)
        {
            manager.Blocks.Insert(0, new Section_GDAT());
            manager.Blocks.Add(new Section_GDAT());
        }
        string path = Path.Combine(directory, "existing.gci");
        byte[] original = { 1, 2, 3, 4 };
        File.WriteAllBytes(path, original);

        Assert.Throws<InvalidDataException>(() => manager.WriteFile(path, SaveFileGame.BFBB, platform, out _));

        Assert.Equal(original, File.ReadAllBytes(path));
    }

    [Fact]
    public void MissingGciPrefixStillCalculatesChecksumAndWarnsAboutConversion()
    {
        var manager = new SaveFileManager();
        manager.ReadFile(OriginalSave(), SaveFileGame.BFBB, Platform.GameCube);
        var converted = new SaveFileManager { Blocks = manager.Blocks };
        string path = Path.Combine(directory, "raw.dat");

        converted.WriteFile(path, SaveFileGame.BFBB, Platform.GameCube, out string comment);

        byte[] data = File.ReadAllBytes(path);
        Assert.Contains("GCI data", comment);
        Assert.Equal(0xE000, data.Length);
        Assert.Equal("GDAT", Encoding.ASCII.GetString(data, 0, 4));
        Assert.Equal(0xA2F73A74u, BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(12)));
    }

    [Fact]
    public void OtherGamesRetainTheirExistingChecksumBehavior()
    {
        var gdat = new Section_GDAT { Checksum = 123 };
        var manager = new SaveFileManager { Blocks = new List<Block> { gdat, new Section_ROOM() } };
        string path = Path.Combine(directory, "movie.dat");

        manager.WriteFile(path, SaveFileGame.Movie, Platform.GameCube, out _);

        Assert.Equal(123u, gdat.Checksum);
        Assert.Equal(123, BinaryPrimitives.ReadInt32BigEndian(File.ReadAllBytes(path).AsSpan(12)));
    }
}
