using IndustrialPark.Assets;
using SharpDX;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace IndustrialPark.RenderData;

[StructLayout(LayoutKind.Explicit, Size = 0x210)]
public struct FogLightRenderData
{
    [FieldOffset(0)]
    public Matrix worldViewProjection;

    [FieldOffset(0x40)]
    public Matrix world;

    [FieldOffset(0x80)]
    public Vector4 ColorMultiplier;

    [FieldOffset(0x90)]
    public Vector4 MaterialColor;

    [FieldOffset(0xA0)]
    public Vector4 UvAnimOffset;

    [FieldOffset(0xB0)]
    public Vector4 FogColor;

    [FieldOffset(0xC0)]
    public float FogStart;

    [FieldOffset(0xC4)]
    public float FogEnd;

    [FieldOffset(0xC8)]
    private int fogEnable;

    [FieldOffset(0xCC)]
    private int vertexColorEnable;

    [FieldOffset(0xD0)]
    public DirectionalLightArray DirectionalLights;

    [FieldOffset(0x1D0)]
    public Vector4 AmbientColor;

    [FieldOffset(0x1E0)]
    private int lightingEnable;

    [FieldOffset(0x1E4)]
    public float DiffuseMult;

    [FieldOffset(0x1E8)]
    public float AmbientMult;

    [FieldOffset(0x1F0)]
    public Vector4 SelectedObjectColor;

    [FieldOffset(0x200)]
    public float AlphaDiscard;

    public bool FogEnable
    {
        readonly get => fogEnable != 0;
        set => fogEnable = value ? 1 : 0;
    }

    public bool VertexColorEnable
    {
        readonly get => vertexColorEnable != 0;
        set => vertexColorEnable = value ? 1 : 0;
    }

    public bool LightingEnable
    {
        readonly get => lightingEnable != 0;
        set => lightingEnable = value ? 1 : 0;
    }
}

[InlineArray(AssetLKIT.MAX_DIRECTIONAL_LIGHTS)]
public struct DirectionalLightArray
{
    private DirectionalLight element;
}

[StructLayout(LayoutKind.Sequential, Size = 0x20)]
public struct DirectionalLight
{
    public Vector4 Direction;
    public Vector4 Color;
}
