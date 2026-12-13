using System;
using System.Collections.Generic;
using HipHopFile;
using IndustrialPark;
using IndustrialPark.Archives;
using IndustrialPark.Assets;
using Newtonsoft.Json;
using Xunit;

namespace IndustrialParkTest;

public class CustomAssetTypeTests
{
    private static Section_AHDR RoundTripHeader(Section_AHDR header, Platform platform)
    {
        header.fileOffset = 256;
        header.fileSize = header.data.Length;
        using var writer = new BigEndianBinaryWriter();
        header.Write(Game.BFBB, platform, writer);
        writer.BaseStream.Position = header.fileOffset;
        writer.Write(header.data);
        using var reader = new BigEndianBinaryReader(writer.ToArray());
        var result = new Section_AHDR(reader, platform) { Game = Game.BFBB, Platform = platform };
        return result;
    }

    [Theory]
    [InlineData("ABCD")]
    [InlineData("XYZ ")]
    [InlineData("\u00ffX\0 ")]
    public void CustomAssetCodeSurvivesHeaderAssetAndClipboardRoundTrips(string code)
    {
        byte[] data = [1, 2, 3, 4, 5];
        var header = new Section_AHDR("custom", AssetType.Custom, 0, data, Game.BFBB, Platform.PS2)
        {
            customAssetTypeCode = code
        };
        var read = RoundTripHeader(header, Platform.PS2);
        Assert.Equal(AssetType.Custom, read.assetType);
        Assert.Equal(code, read.customAssetTypeCode);
        Assert.Equal(data, read.data);

        var asset = Assert.IsType<AssetGeneric>(AssetService.ConvertHeaderToAsset(read, true, out _));
        Assert.Equal(code.TrimEnd(' '), asset.AssetInfo);
        var clipboard = AssetService.AssetsToClipboard([asset], Platform.PS2, null);
        var json = JsonConvert.SerializeObject(clipboard);
        var restored = JsonConvert.DeserializeObject<List<AssetClipboard>>(json);
        var pasted = Assert.Single(AssetService.ClipboardToAssets(Platform.PS2, Game.BFBB, false, false, _ => false, false, restored));
        var reread = RoundTripHeader(pasted.BuildAHDR(Platform.PS2), Platform.PS2);
        Assert.Equal(code, reread.customAssetTypeCode);
        Assert.Equal(data, reread.data);
    }

    [Theory]
    [InlineData(Platform.PS2, Endianness.Little)]
    [InlineData(Platform.GameCube, Endianness.Big)]
    public void UnknownDynaHashUsesGenericEditorAndSurvivesRoundTrip(Platform platform, Endianness endianness)
    {
        const uint hash = 0x12345678;
        uint id = HipHopFile.Functions.BKDRHash("dynamic");
        using var writer = new EndianBinaryWriter(endianness);
        writer.Write(id);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)0x1D);
        writer.Write(hash);
        writer.Write((short)3);
        writer.Write((short)7);
        writer.Write(0x10203040);
        byte[] data = writer.ToArray();
        var header = new Section_AHDR("dynamic", AssetType.CustomDyna, 0, data, Game.BFBB, platform);
        var read = RoundTripHeader(header, platform);
        Assert.Equal(AssetType.CustomDyna, read.assetType);
        Assert.True(read.IsDyna);
        var asset = Assert.IsType<DynaGeneric>(AssetService.ConvertHeaderToAsset(read, true, out _));
        Assert.Equal(hash, (uint)asset.Type);
        Assert.Equal("0x12345678", asset.AssetInfo);
        Assert.Equal("Custom Dyna", asset.TypeString);
        Assert.Equal(data, asset.Serialize(endianness));
        var rebuilt = RoundTripHeader(asset.BuildAHDR(platform), platform);
        Assert.Equal(AssetType.CustomDyna, rebuilt.assetType);
        Assert.Equal(data, rebuilt.data);
    }

    [Theory]
    [InlineData(Platform.PS2, Endianness.Little)]
    [InlineData(Platform.GameCube, Endianness.Big)]
    public void ImportedCustomDynaWithDifferentEmbeddedIdUsesGenericEditor(Platform platform, Endianness endianness)
    {
        using var writer = new EndianBinaryWriter(endianness);
        writer.Write(0x87654321u);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)0x1D);
        writer.Write(0x12345678u);
        writer.Write((short)3);
        writer.Write((short)7);
        writer.Write(0x10203040);
        byte[] source = writer.ToArray();
        var header = new Section_AHDR("renamed", AssetType.CustomDyna, 0, source, Game.BFBB, platform);

        var asset = Assert.IsType<DynaGeneric>(AssetService.ConvertHeaderToAsset(header, true, out _));
        Assert.Equal("0x12345678", asset.AssetInfo);
        byte[] built = asset.Serialize(endianness);
        using var reader = new EndianBinaryReader(built, endianness);
        Assert.Equal(header.assetID, reader.ReadUInt32());
        Assert.Equal(source[4..], built[4..]);
        Assert.Equal(0x87654321u, new EndianBinaryReader(source, endianness).ReadUInt32());
    }

    [Fact]
    public void HipAndIniRoundTripPreserveCustomAssetAndDyna()
    {
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "IndustrialParkCustomTest-" + Guid.NewGuid());
        System.IO.Directory.CreateDirectory(folder);
        try
        {
            var custom = new Section_AHDR("custom", AssetType.Custom, 0, [1, 2, 3], Game.BFBB, Platform.PS2)
            {
                customAssetTypeCode = "X;Z "
            };
            using var writer = new EndianBinaryWriter(Endianness.Little);
            writer.Write(HipHopFile.Functions.BKDRHash("dynamic"));
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((ushort)0x1D);
            writer.Write(0x12345678u);
            writer.Write((short)1);
            writer.Write((short)2);
            byte[] dynaData = writer.ToArray();
            var dyna = new Section_AHDR("dynamic", AssetType.CustomDyna, 0, dynaData, Game.BFBB, Platform.PS2);
            var dict = new Section_DICT();
            dict.ATOC.AHDRList.AddRange([custom, dyna]);
            dict.LTOC.LHDRList.Add(new Section_LHDR
            {
                layerType = 0,
                assetIDlist = [custom.assetID, dyna.assetID],
                LDBG = new Section_LDBG(0)
            });
            var pack = ArchiveService.GeneratePACK(Platform.PS2, Game.BFBB, new DateTime(2003, 10, 1), "test");
            var hip = new HipFile(Game.BFBB, Platform.PS2, pack, dict, new Section_HIPB());
            string path = System.IO.Path.Combine(folder, "test.hip");
            hip.ToFile(path);
            var read = HipFile.FromPath(path);
            read.ToIni(System.IO.Path.Combine(folder, "unpacked"), true, false);
            string iniPath = System.IO.Path.Combine(folder, "unpacked", "Settings.ini");
            string ini = System.IO.File.ReadAllText(iniPath);
            Assert.Contains(";CustomDyna;", ini);
            var imported = HipFile.FromINI(iniPath);
            var importedDyna = Assert.Single(imported.DICT.ATOC.AHDRList, h => h.assetID == dyna.assetID);
            Assert.Equal(AssetType.CustomDyna, importedDyna.assetType);
            Assert.Equal(dynaData, importedDyna.data);
            imported.ToFile(path);
            var reread = HipFile.FromPath(path);
            var customRead = Assert.Single(reread.DICT.ATOC.AHDRList, h => h.assetID == custom.assetID);
            var dynaRead = Assert.Single(reread.DICT.ATOC.AHDRList, h => h.assetID == dyna.assetID);
            Assert.Equal(AssetType.Custom, customRead.assetType);
            Assert.Equal("X;Z ", customRead.customAssetTypeCode);
            Assert.Equal(custom.data, customRead.data);
            Assert.Equal(AssetType.CustomDyna, dynaRead.assetType);
            Assert.Equal(dynaData, dynaRead.data);
        }
        finally
        {
            System.IO.Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void KnownGenericAssetsKeepTheirExistingListInfo()
    {
        var ordinary = new AssetGeneric("ordinary", AssetType.RawImage, [1]);
        Assert.Equal("", ordinary.AssetInfo);

        using var writer = new EndianBinaryWriter(Endianness.Little);
        writer.Write(HipHopFile.Functions.BKDRHash("dynamic"));
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)0x1D);
        writer.Write((uint)DynaType.effect__Waterhose);
        writer.Write((short)1);
        writer.Write((short)0);
        var header = new Section_AHDR("dynamic", AssetType.WaterHose, 0, writer.ToArray(), Game.BFBB, Platform.PS2);
        var dyna = Assert.IsType<DynaGeneric>(AssetService.ConvertHeaderToAsset(header, false, out _));
        Assert.Equal("", dyna.AssetInfo);
        Assert.Equal(DynaType.effect__Waterhose.ToString(), dyna.TypeString);
    }

    [Fact]
    public void KnownTypesAndUnknownHashesAreDistinguished()
    {
        Assert.Equal(AssetType.TextBox, DynaType.game_object__text_box.ToAssetType());
        Assert.Equal(AssetType.CustomDyna, ((DynaType)0x12345678).ToAssetType());
        var header = new Section_AHDR("known", AssetType.Text, 0, [1], Game.BFBB, Platform.PS2);
        Assert.Equal(AssetType.Text, RoundTripHeader(header, Platform.PS2).assetType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCDE")]
    [InlineData("\u0100")]
    public void InvalidCustomCodesCannotBeSerialized(string code)
    {
        var header = new Section_AHDR("invalid", AssetType.Custom, 0, [1], Game.BFBB, Platform.PS2)
        {
            customAssetTypeCode = code
        };
        Assert.Throws<System.IO.InvalidDataException>(() => RoundTripHeader(header, Platform.PS2));
    }
}
