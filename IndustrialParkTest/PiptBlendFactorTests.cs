using HipHopFile;
using IndustrialPark.Assets;
using SDL3;
using Xunit;

namespace IndustrialParkTest;

public class PiptBlendFactorTests
{
    [Theory]
    [InlineData(BlendFactorType.Zero, SDL.GPUBlendFactor.Zero)]
    [InlineData(BlendFactorType.One, SDL.GPUBlendFactor.One)]
    [InlineData(BlendFactorType.SourceColor, SDL.GPUBlendFactor.SrcColor)]
    [InlineData(BlendFactorType.InverseSourceColor, SDL.GPUBlendFactor.OneMinusSrcColor)]
    [InlineData(BlendFactorType.SourceAlpha, SDL.GPUBlendFactor.SrcAlpha)]
    [InlineData(BlendFactorType.InverseSourceAlpha, SDL.GPUBlendFactor.OneMinusSrcAlpha)]
    [InlineData(BlendFactorType.DestinationAlpha, SDL.GPUBlendFactor.DstAlpha)]
    [InlineData(BlendFactorType.InverseDestinationAlpha, SDL.GPUBlendFactor.OneMinusDstAlpha)]
    [InlineData(BlendFactorType.DestinationColor, SDL.GPUBlendFactor.DstColor)]
    [InlineData(BlendFactorType.InverseDestinationColor, SDL.GPUBlendFactor.OneMinusDstColor)]
    [InlineData(BlendFactorType.SourceAlphaSaturated, SDL.GPUBlendFactor.SrcAlphaSaturate)]
    public void RenderWareBlendFactorsMapToEquivalentSdlFactors(BlendFactorType input, SDL.GPUBlendFactor expected)
    {
        var pipe = new PipeInfo(Game.BFBB) { SourceBlend = input, DestinationBlend = input };
        Assert.Equal(expected, pipe.GetGpuBlendFactor(true));
        Assert.Equal(expected, pipe.GetGpuBlendFactor(false));
    }

    [Fact]
    public void UnspecifiedBlendFactorsPreserveSourceAndDestinationDefaults()
    {
        var pipe = new PipeInfo(Game.BFBB) { SourceBlend = BlendFactorType.None, DestinationBlend = BlendFactorType.None };
        Assert.Equal(SDL.GPUBlendFactor.Zero, pipe.GetGpuBlendFactor(true));
        Assert.Equal(SDL.GPUBlendFactor.One, pipe.GetGpuBlendFactor(false));
    }
}
