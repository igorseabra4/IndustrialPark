using System;
using System.Runtime.InteropServices;
using IndustrialPark.RenderData;
using SharpDX;
using Xunit;

namespace IndustrialParkTest
{
    public class RenderDataLayoutTests
    {
        [StructLayout(LayoutKind.Explicit, Size = 0x80)]
        private struct LegacyJspRenderData
        {
            [FieldOffset(0)] public Matrix worldViewProjection;
            [FieldOffset(0x40)] public Vector4 MaterialColor;
            [FieldOffset(0x50)] public Vector4 FogColor;
            [FieldOffset(0x60)] public float FogStart;
            [FieldOffset(0x64)] public float FogEnd;
            [FieldOffset(0x68)] public bool FogEnable;
            [FieldOffset(0x6C)] public bool VertexColorEnable;
            [FieldOffset(0x70)] public Vector4 SelectedObjectColor;
        }

        [StructLayout(LayoutKind.Explicit, Size = 0x210)]
        private struct LegacyFogLightRenderData
        {
            [FieldOffset(0)] public Matrix worldViewProjection;
            [FieldOffset(0x40)] public Matrix world;
            [FieldOffset(0x80)] public Vector4 ColorMultiplier;
            [FieldOffset(0x90)] public Vector4 MaterialColor;
            [FieldOffset(0xA0)] public Vector4 UvAnimOffset;
            [FieldOffset(0xB0)] public Vector4 FogColor;
            [FieldOffset(0xC0)] public float FogStart;
            [FieldOffset(0xC4)] public float FogEnd;
            [FieldOffset(0xC8)] public bool FogEnable;
            [FieldOffset(0xCC)] public bool VertexColorEnable;
            [FieldOffset(0xD0), MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public DirectionalLight[] DirectionalLights;
            [FieldOffset(0x1D0)] public Vector4 AmbientColor;
            [FieldOffset(0x1E0)] public bool LightingEnable;
            [FieldOffset(0x1E4)] public float DiffuseMult;
            [FieldOffset(0x1E8)] public float AmbientMult;
            [FieldOffset(0x1F0)] public Vector4 SelectedObjectColor;
            [FieldOffset(0x200)] public float AlphaDiscard;
        }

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
            Assert.Equal(0x80, Marshal.SizeOf<JspRenderData>());
            Assert.Equal(0x210, Marshal.SizeOf<FogLightRenderData>());
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void JspRawLayoutMatchesLegacyMarshaledShaderBytes(bool fog, bool vertexColor)
        {
            var actual = new JspRenderData
            {
                worldViewProjection = Matrix.Translation(1, 2, 3),
                MaterialColor = new Vector4(0.1f, 0.2f, 0.3f, 0.4f),
                FogColor = new Vector4(0.5f, 0.6f, 0.7f, 0.8f),
                FogStart = 3,
                FogEnd = 8,
                FogEnable = fog,
                VertexColorEnable = vertexColor,
                SelectedObjectColor = new Vector4(1, 2, 3, 4)
            };
            var legacy = new LegacyJspRenderData
            {
                worldViewProjection = actual.worldViewProjection,
                MaterialColor = actual.MaterialColor,
                FogColor = actual.FogColor,
                FogStart = actual.FogStart,
                FogEnd = actual.FogEnd,
                FogEnable = fog,
                VertexColorEnable = vertexColor,
                SelectedObjectColor = actual.SelectedObjectColor
            };
            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf<LegacyJspRenderData>());
            try
            {
                Marshal.StructureToPtr(legacy, memory, false);
                var expected = new byte[Marshal.SizeOf<LegacyJspRenderData>()];
                Marshal.Copy(memory, expected, 0, expected.Length);
                var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref actual, 1));
                Assert.Equal(expected, bytes.ToArray());
                Assert.Equal(fog, actual.FogEnable);
                Assert.Equal(vertexColor, actual.VertexColorEnable);
            }
            finally
            {
                Marshal.FreeHGlobal(memory);
            }
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, true, true)]
        [InlineData(true, false, true)]
        [InlineData(true, true, false)]
        [InlineData(true, true, true)]
        public void FogLightRawLayoutMatchesLegacyMarshaledShaderBytes(bool fog, bool vertexColor, bool lighting)
        {
            var actual = new FogLightRenderData
            {
                worldViewProjection = Matrix.Translation(1, 2, 3),
                world = Matrix.Scaling(2, 3, 4),
                ColorMultiplier = new Vector4(1, 2, 3, 4),
                MaterialColor = new Vector4(5, 6, 7, 8),
                UvAnimOffset = new Vector4(9, 10, 11, 12),
                FogColor = new Vector4(13, 14, 15, 16),
                FogStart = 3,
                FogEnd = 8,
                FogEnable = fog,
                VertexColorEnable = vertexColor,
                AmbientColor = new Vector4(17, 18, 19, 20),
                LightingEnable = lighting,
                DiffuseMult = 0.3f,
                AmbientMult = 0.7f,
                SelectedObjectColor = new Vector4(21, 22, 23, 24),
                AlphaDiscard = 0.25f
            };
            var legacy = new LegacyFogLightRenderData
            {
                worldViewProjection = actual.worldViewProjection,
                world = actual.world,
                ColorMultiplier = actual.ColorMultiplier,
                MaterialColor = actual.MaterialColor,
                UvAnimOffset = actual.UvAnimOffset,
                FogColor = actual.FogColor,
                FogStart = actual.FogStart,
                FogEnd = actual.FogEnd,
                FogEnable = fog,
                VertexColorEnable = vertexColor,
                DirectionalLights = new DirectionalLight[8],
                AmbientColor = actual.AmbientColor,
                LightingEnable = lighting,
                DiffuseMult = actual.DiffuseMult,
                AmbientMult = actual.AmbientMult,
                SelectedObjectColor = actual.SelectedObjectColor,
                AlphaDiscard = actual.AlphaDiscard
            };
            for (int i = 0; i < 8; i++)
            {
                var light = new DirectionalLight
                {
                    Direction = new Vector4(i + 1, i + 2, i + 3, i + 4),
                    Color = new Vector4(i + 5, i + 6, i + 7, i + 8)
                };
                actual.DirectionalLights[i] = light;
                legacy.DirectionalLights[i] = light;
            }

            IntPtr memory = Marshal.AllocHGlobal(Marshal.SizeOf<LegacyFogLightRenderData>());
            try
            {
                Marshal.StructureToPtr(legacy, memory, false);
                var expected = new byte[Marshal.SizeOf<LegacyFogLightRenderData>()];
                Marshal.Copy(memory, expected, 0, expected.Length);
                var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref actual, 1));
                Assert.Equal(0x210, bytes.Length);
                Assert.Equal(expected.AsSpan(0, 0x1EC).ToArray(), bytes[..0x1EC].ToArray());
                Assert.Equal(expected.AsSpan(0x1F0, 0x14).ToArray(), bytes.Slice(0x1F0, 0x14).ToArray());
                Assert.Equal(fog, actual.FogEnable);
                Assert.Equal(vertexColor, actual.VertexColorEnable);
                Assert.Equal(lighting, actual.LightingEnable);
            }
            finally
            {
                Marshal.DestroyStructure<LegacyFogLightRenderData>(memory);
                Marshal.FreeHGlobal(memory);
            }
        }
    }
}
