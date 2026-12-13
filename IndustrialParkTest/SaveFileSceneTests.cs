using HipHopFile;
using IndustrialPark;
using IndustrialPark.Archives;
using IndustrialPark.Assets;
using IndustrialPark.SaveFile;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Xunit;

namespace IndustrialParkTest;

public class SaveFileSceneTests
{
    private static Archive CreateArchive(bool autoLayers = false) =>
        new Archive(Platform.GameCube, Game.BFBB, DateTime.Now, "test", autoLayers, false, false);

    private sealed class SceneAsset : BaseAsset
    {
        public SceneAsset(string name, AssetType type, uint id, bool persistent = true)
            : base(name, type, BaseAssetType.Unknown_Other)
        {
            assetID = id;
            StateIsPersistent = persistent;
        }
    }

    private sealed class SerialFixture
    {
        private readonly List<bool> bits = new List<bool>();

        public void Bits(uint value, int count)
        {
            for (int i = 0; i < count; i++)
                bits.Add((value & (1u << i)) != 0);
        }

        public void Bytes(params byte[] values)
        {
            foreach (byte value in values)
                Bits(value, 8);
        }

        public void Header()
        {
            Bits(1, 1);
            Bytes(0x3F, 0xC0, 0, 0, 0xC0, 0, 0, 0);
        }

        public byte[] Data(int size = 400, Endianness endian = Endianness.Big)
        {
            var data = new byte[size];
            for (int i = 0; i < bits.Count; i++)
            {
                int byteInWord = (i % 32) / 8;
                int index = (i / 32) * 4 + (endian == Endianness.Big ? 3 - byteInWord : byteInWord);
                if (bits[i])
                    data[index] |= (byte)(1 << (i % 8));
            }
            return data;
        }
    }

    [Fact]
    public void ReadsGameCubeHeaderFromGoldenWords()
    {
        byte[] golden = { 0, 1, 0x80, 0x7F, 0, 0, 1, 0x80, 0, 0, 0, 0 };
        var reader = new BitReader(golden, Endianness.Big);

        Assert.True(reader.ReadBit());
        Assert.Equal(1.5f, reader.ReadFloat());
        Assert.Equal(-2f, reader.ReadFloat());
        Assert.Equal(65, reader.BitPosition);

        var fixture = new SerialFixture();
        fixture.Header();
        Assert.Equal(golden, fixture.Data(12));
    }

    [Theory]
    [InlineData(Endianness.Big)]
    [InlineData(Endianness.Little)]
    public void ReadsMemoryValuesAtEveryWordAlignment(Endianness endian)
    {
        for (int alignment = 0; alignment < 32; alignment++)
        {
            var fixture = new SerialFixture();
            fixture.Bits(0, alignment);
            fixture.Bits(0x55, 7);
            fixture.Bytes(0xA6);
            fixture.Bytes(endian == Endianness.Big ? new byte[] { 0x81, 0x23 } : new byte[] { 0x23, 0x81 });
            fixture.Bytes(endian == Endianness.Big ? new byte[] { 0xFB, 0x2E } : new byte[] { 0x2E, 0xFB });
            fixture.Bytes(endian == Endianness.Big ? new byte[] { 0xFE, 0xDC, 0xBA, 0x98 } : new byte[] { 0x98, 0xBA, 0xDC, 0xFE });
            fixture.Bytes(endian == Endianness.Big ? new byte[] { 0x41, 0x48, 0, 0 } : new byte[] { 0, 0, 0x48, 0x41 });
            var reader = new BitReader(fixture.Data(endian: endian), endian);

            reader.ReadBits(alignment);
            Assert.Equal(0x55u, reader.ReadB7());
            Assert.Equal((byte)0xA6, reader.ReadByte());
            Assert.Equal((ushort)0x8123, reader.ReadUInt16());
            Assert.Equal((short)-1234, reader.ReadInt16());
            Assert.Equal(0xFEDCBA98u, reader.ReadUInt32());
            Assert.Equal(12.5f, reader.ReadFloat());
            Assert.Equal(alignment + 111, reader.BitPosition);
        }
    }

    [Fact]
    public void RejectsInvalidAndTruncatedReadsWithoutAdvancing()
    {
        Assert.Throws<ArgumentNullException>(() => new BitReader(null));
        Assert.Throws<ArgumentException>(() => new BitReader(new byte[3]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BitReader(new byte[4], Endianness.Unknown));
        var reader = new BitReader(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF }, Endianness.Big);
        Assert.Throws<ArgumentOutOfRangeException>(() => reader.ReadBits(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => reader.ReadBits(33));
        Assert.Equal(0u, reader.ReadBits(0));
        Assert.Equal(0x7FFFFFFFu, reader.ReadBits(31));
        Assert.Throws<EndOfStreamException>(() => reader.ReadUInt32());
        Assert.Equal(31, reader.BitPosition);
        Assert.True(reader.ReadBit());
        Assert.Throws<EndOfStreamException>(() => reader.ReadBit());
        Assert.Equal(32, reader.BitPosition);
    }

    [Fact]
    public void IntegerFieldValuesEnforceBitWidthsAndPreserveSignedAndFloatBits()
    {
        var archive = CreateArchive();
        int layer = archive.AddLayer();
        archive.AddNewAsset(new SceneAsset("pickup", AssetType.Pickup, 1), layer);
        archive.AddNewAsset(new SceneAsset("destructible", AssetType.DestructibleObject, 2), layer);
        archive.AddNewAsset(new SceneAsset("timer", AssetType.Timer, 3), layer);
        archive.AddNewAsset(new SceneAsset("counter", AssetType.Counter, 4), layer);
        var fixture = new SerialFixture();
        fixture.Header();
        var state = SaveFileScene.Read(archive, Platform.GameCube, fixture.Data());
        var fields = state.Assets.SelectMany(a => a.Fields).ToArray();
        Assert.Contains(fields, f => f.Type == SaveFileScene.DataType.Bit7);
        Assert.Contains(fields, f => f.Type == SaveFileScene.DataType.U32);
        foreach (var field in fields)
        {
            long min = field.Type == SaveFileScene.DataType.S16 ? short.MinValue : 0;
            long max = field.Type == SaveFileScene.DataType.S16 ? short.MaxValue : (1L << field.BitWidth) - 1;
            field.IntegerValue = max;
            Assert.Equal(max, field.IntegerValue);
            Assert.Throws<ArgumentOutOfRangeException>(() => field.IntegerValue = max + 1);
            Assert.Equal(max, field.IntegerValue);
            field.IntegerValue = min;
            Assert.Equal(min, field.IntegerValue);
            Assert.Throws<ArgumentOutOfRangeException>(() => field.IntegerValue = min - 1);
            Assert.Equal(min, field.IntegerValue);
        }
        var signed = fields.Single(f => f.Type == SaveFileScene.DataType.S16);
        signed.IntegerValue = -32768;
        Assert.Equal(short.MinValue, signed.Value);
        var floating = fields.Single(f => f.Type == SaveFileScene.DataType.Float);
        floating.IntegerValue = 0xC1480000L;
        Assert.Equal(-12.5f, floating.Value);
    }

    [Theory]
    [InlineData(16, 16, 400)]
    [InlineData(400, 16, 400)]
    [InlineData(400, 401, 400)]
    [InlineData(400, 400, 399)]
    public void RejectsSceneSectionsThatCannotContainTheirRoomBuffer(int blockSize, int used, int available)
    {
        var gci = new List<byte>(new byte[0x6040]);
        gci.AddRange(new byte[] { (byte)'J', (byte)'F', (byte)'0', (byte)'1' });
        foreach (int value in new[] { blockSize, used })
            gci.AddRange(new byte[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value });
        gci.AddRange(new byte[available]);
        var manager = new SaveFileManager();

        Assert.Throws<InvalidDataException>(() => manager.ReadFile(gci.ToArray(), SaveFileGame.BFBB, Platform.GameCube));
    }
}
