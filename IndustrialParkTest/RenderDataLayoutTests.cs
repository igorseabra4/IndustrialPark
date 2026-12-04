using System.Runtime.InteropServices;
using System;
using System.IO;
using System.Linq;
using IndustrialPark;
using IndustrialPark.Assets;
using IndustrialPark.RenderData;
using Xunit;

namespace IndustrialParkTest
{
    public class RenderDataLayoutTests
    {
        [Fact]
        public void ConstantBufferRenderDataSizes_AreMultiplesOfSixteen()
        {
            Assert.Equal(0, Marshal.SizeOf<SharpDX.Matrix>() % 16);
            Assert.Equal(0, Marshal.SizeOf<JspRenderData>() % 16);
            Assert.Equal(0, Marshal.SizeOf<FogLightRenderData>() % 16);
        }

        [Fact]
        public void ExplicitRenderDataLayouts_MatchExpectedShaderSizes()
        {
            Assert.Equal(0x90, Marshal.SizeOf<JspRenderData>());
            Assert.Equal(0x210, Marshal.SizeOf<FogLightRenderData>());
            Assert.Equal(0x80, Marshal.OffsetOf<JspRenderData>(nameof(JspRenderData.AlphaDiscard)).ToInt32());
        }

        [Theory]
        [InlineData(0x0000, 0)]
        [InlineData(0x4000, 100)]
        [InlineData(0x8000, 150)]
        [InlineData(0xC000, 200)]
        [InlineData(0xC002, 0)]
        public void RatProtoJspAlphaDiscard_FollowsNodeFlags(int flags, int expected)
        {
            var node = new xJSPNodeInfo { nodeFlags = (ushort)flags };
            Assert.Equal(expected, node.AlphaDiscard);
        }

        [Fact]
        public void JspNodes_AreOrderedAcrossAssetsBySortOrderThenDepthWrite()
        {
            var nodes = new[]
            {
                new xJSPNodeInfo { sortOrder = 2 },
                new xJSPNodeInfo { sortOrder = 0, nodeFlags = 2 },
                new xJSPNodeInfo { sortOrder = 1 },
                new xJSPNodeInfo { sortOrder = 0 },
                new xJSPNodeInfo { sortOrder = 2, nodeFlags = 2 }
            };
            var entries = Enumerable.Range(0, nodes.Length)
                .Select(i => (Asset: (AssetJSP)null, AtomicIndex: i, NodeInfos: nodes));

            Assert.Equal(new[] { 3, 1, 2, 0, 4 },
                SharpRenderer.OrderJspNodes(entries).Select(n => n.AtomicIndex));
        }

        [Theory]
        [InlineData("VS", "vs_5_0")]
        [InlineData("PS", "ps_5_0")]
        public void JspShader_CompilesUsingRuntimeCompiler(string entryPoint, string profile)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "SharpDX", "Shader_JSP.hlsl");
            using var shader = SharpDX.D3DCompiler.ShaderBytecode.CompileFromFile(path, entryPoint, profile);
            Assert.NotNull(shader.Bytecode);
        }
    }
}
