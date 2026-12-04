using IndustrialPark;
using IndustrialPark.Archives;
using IndustrialPark.Assets;
using SharpDX;
using System;
using System.Runtime.CompilerServices;
using Xunit;

namespace IndustrialParkTest;

public class AssetTransformerTests
{
    [Theory]
    [InlineData(10f, -2f, -2f, "second")]
    [InlineData(-2f, 10f, -2f, "first")]
    [InlineData(10f, 10f, 10f, "first")]
    public void DropAssetsProcessesLowestPositionFirst(float firstY, float secondY, float thirdY, string expected)
    {
        // The position getter stops the operation before renderer or archive setup is needed.
        var renderer = (SharpRenderer)RuntimeHelpers.GetUninitializedObject(typeof(SharpRenderer));
        var assets = new[]
        {
            new TestAsset("first", firstY),
            new TestAsset("second", secondY),
            new TestAsset("third", thirdY)
        };

        var exception = Assert.Throws<InvalidOperationException>(() =>
            AssetTransformer.DropAssets(renderer, [.. assets]));

        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public void DropAssetsSkipsTriggersAndVolumes()
    {
        var trigger = new AssetTRIG("trigger", new Vector3(0f, 10f, 0f), AssetTemplate.Sphere_Trigger);
        var volume = new AssetVOLU("volume", new Vector3(0f, -2f, 0f), AssetTemplate.Volume_Sphere);

        AssetTransformer.DropAssets(null, [trigger, volume]);

        Assert.Equal(10f, (float)trigger.PositionY);
        Assert.Equal(-2f, (float)volume.PositionY);
    }

    private sealed class TestAsset(string name, float y) : IClickableAsset
    {
        public AssetSingle PositionX { get => throw new InvalidOperationException(name); set => throw new NotSupportedException(); }
        public AssetSingle PositionY { get; set; } = y;
        public AssetSingle PositionZ { get; set; }
        public uint assetID => 0;
        public bool isSelected => false;
        public float? GetIntersectionPosition(SharpRenderer renderer, Ray ray) => throw new NotSupportedException();
        public BoundingBox GetBoundingBox() => throw new NotSupportedException();
    }
}
