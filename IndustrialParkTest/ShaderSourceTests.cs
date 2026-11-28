using System.Reflection;
using IndustrialPark;
using SharpDX.D3DCompiler;
using Xunit;

namespace IndustrialParkTest;

public class ShaderSourceTests
{
    [Theory]
    [InlineData("Basic")]
    [InlineData("Default")]
    [InlineData("Tinted")]
    [InlineData("FogLight")]
    [InlineData("JSP")]
    [InlineData("Outline")]
    public void EmbeddedShadersCompileForBothStages(string name)
    {
        var type = typeof(SharpRenderer).Assembly.GetType("IndustrialPark.ShaderSources", throwOnError: true);
        var source = (string)type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic).GetRawConstantValue();

        using var vertexShader = ShaderBytecode.Compile(source, "VS", "vs_5_0");
        using var pixelShader = ShaderBytecode.Compile(source, "PS", "ps_5_0");
        Assert.NotNull(vertexShader.Bytecode);
        Assert.NotNull(pixelShader.Bytecode);
    }
}
