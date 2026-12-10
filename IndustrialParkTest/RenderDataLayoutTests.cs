using System.Runtime.InteropServices;
using System;
using System.IO;
using System.Linq;
using IndustrialPark;
using IndustrialPark.Assets;
using IndustrialPark.RenderData;
using RenderWareFile;
using RenderWareFile.Sections;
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
            Assert.Equal(0x84, Marshal.OffsetOf<JspRenderData>(nameof(JspRenderData.LightmapEnable)).ToInt32());
        }

        [Fact]
        public void RenderWareVertexLayout_PreservesNormalAndAddsSecondUv()
        {
            Assert.Equal(48, Marshal.SizeOf<VertexColoredTexturedNormalized>());
            Assert.Equal(28, Marshal.OffsetOf<VertexColoredTexturedNormalized>(nameof(VertexColoredTexturedNormalized.Normal)).ToInt32());
            Assert.Equal(40, Marshal.OffsetOf<VertexColoredTexturedNormalized>(nameof(VertexColoredTexturedNormalized.TextureCoordinate2)).ToInt32());
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void JspLightmap_UsesDualTextureInEitherEffectSlot(bool secondSlot)
        {
            var dual = new MaterialEffectDualTextures();
            dual.Texture.DiffuseTextureName = "lightmap";
            var effect = new MaterialEffectsPLG_0120 { value = MaterialEffectType.DualTextures };
            if (secondSlot)
                effect.materialEffect2 = dual;
            else
                effect.materialEffect1 = dual;
            var material = new Material_0007(new MaterialStruct_0001(), null, new Extension_0003(new RWSection[] { effect }));

            Assert.Equal("lightmap", RenderWareModelFile.GetJspLightmapName(material, true));
            Assert.Null(RenderWareModelFile.GetJspLightmapName(material, false));
            dual.Texture = null;
            Assert.Null(RenderWareModelFile.GetJspLightmapName(material, true));
        }

        [Fact]
        public void JspLightmap_IgnoresOtherMaterialEffects()
        {
            var effect = new MaterialEffectsPLG_0120 { MaterialEffectType = MaterialEffectType.DualTexturesUvTransformation };
            ((MaterialEffectDualTextures)effect.materialEffect1).Texture.DiffuseTextureName = "not-a-lightmap";
            var material = new Material_0007(new MaterialStruct_0001(), null, new Extension_0003(new RWSection[] { effect }));

            Assert.Null(RenderWareModelFile.GetJspLightmapName(material, true));
            Assert.Null(RenderWareModelFile.GetJspLightmapName(null, true));
        }

        [Theory]
        [InlineData(MaterialEffectType.DualTextures, false)]
        [InlineData(MaterialEffectType.DualTextures, true)]
        [InlineData(MaterialEffectType.DualTexturesUvTransformation, false)]
        [InlineData(MaterialEffectType.DualTexturesUvTransformation, true)]
        public void DualTextureEffect_DetectsBothSlotsAndCombinedUvEffects(MaterialEffectType type, bool secondSlot)
        {
            var dual = new MaterialEffectDualTextures
            {
                SourceBlendMode = RenderWareFile.Sections.BlendFactorType.SourceAlpha,
                DestBlendMode = RenderWareFile.Sections.BlendFactorType.InverseSourceAlpha
            };
            dual.Texture.DiffuseTextureName = "detail";
            var effect = new MaterialEffectsPLG_0120 { value = type };
            if (secondSlot)
                effect.materialEffect2 = dual;
            else
                effect.materialEffect1 = dual;
            var material = new Material_0007(new MaterialStruct_0001(), null, new Extension_0003(new RWSection[] { effect }));

            var (modelEffect, jspEffect) = RenderWareModelFile.GetDualTextureEffects(material);
            Assert.Same(dual, modelEffect);
            Assert.Equal(type == MaterialEffectType.DualTextures ? null : dual, jspEffect);
            dual.Texture = null;
            Assert.Equal((null, null), RenderWareModelFile.GetDualTextureEffects(material));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DualTextureEffect_KeepsJspLightmapsSeparateFromCombinedEffects(bool combinedFirst)
        {
            var lightmap = new MaterialEffectDualTextures
            {
                SourceBlendMode = RenderWareFile.Sections.BlendFactorType.One,
                DestBlendMode = RenderWareFile.Sections.BlendFactorType.Zero
            };
            lightmap.Texture.DiffuseTextureName = "lightmap";
            var detail = new MaterialEffectDualTextures
            {
                SourceBlendMode = RenderWareFile.Sections.BlendFactorType.SourceAlpha,
                DestBlendMode = RenderWareFile.Sections.BlendFactorType.InverseSourceAlpha
            };
            detail.Texture.DiffuseTextureName = "detail";
            var lightmapEffect = new MaterialEffectsPLG_0120 { value = MaterialEffectType.DualTextures, materialEffect1 = lightmap };
            var detailEffect = new MaterialEffectsPLG_0120 { value = MaterialEffectType.DualTexturesUvTransformation, materialEffect1 = detail };
            RWSection[] effects = combinedFirst ? [detailEffect, lightmapEffect] : [lightmapEffect, detailEffect];
            var material = new Material_0007(new MaterialStruct_0001(), null, new Extension_0003(effects));

            var (modelEffect, jspEffect) = RenderWareModelFile.GetDualTextureEffects(material);
            Assert.Same(combinedFirst ? detail : lightmap, modelEffect);
            Assert.Same(detail, jspEffect);
        }

        [Fact]
        public void DualTextureEffect_RejectsInvalidBlendFactors()
        {
            var effect = new MaterialEffectsPLG_0120 { MaterialEffectType = MaterialEffectType.DualTextures };
            var dual = (MaterialEffectDualTextures)effect.materialEffect1;
            dual.Texture.DiffuseTextureName = "detail";
            var material = new Material_0007(new MaterialStruct_0001(), null, new Extension_0003(new RWSection[] { effect }));
            Assert.Equal((null, null), RenderWareModelFile.GetDualTextureEffects(material));
            dual.SourceBlendMode = RenderWareFile.Sections.BlendFactorType.One;
            dual.DestBlendMode = RenderWareFile.Sections.BlendFactorType.SourceAlphaSaturated;
            Assert.Equal((null, null), RenderWareModelFile.GetDualTextureEffects(material));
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
        [InlineData("PS_Dual", "ps_5_0")]
        public void JspShader_CompilesUsingRuntimeCompiler(string entryPoint, string profile)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "SharpDX", "Shader_JSP.hlsl");
            using var shader = SharpDX.D3DCompiler.ShaderBytecode.CompileFromFile(path, entryPoint, profile);
            Assert.NotNull(shader.Bytecode);
        }

        [Theory]
        [InlineData("VS", "vs_5_0")]
        [InlineData("PS", "ps_5_0")]
        [InlineData("VS_Dual", "vs_5_0")]
        [InlineData("PS_Dual", "ps_5_0")]
        public void FogLightShader_CompilesUsingRuntimeCompiler(string entryPoint, string profile)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Resources", "SharpDX", "Shader_FogLight.hlsl");
            using var shader = SharpDX.D3DCompiler.ShaderBytecode.CompileFromFile(path, entryPoint, profile);
            Assert.NotNull(shader.Bytecode);
        }
    }
}
