using SharpDX;
using System.Runtime.InteropServices;

namespace IndustrialPark.RenderData;

[StructLayout(LayoutKind.Explicit, Size = 0x90)]
public struct JspRenderData
{
    [FieldOffset(0)]
    public Matrix worldViewProjection;

    [FieldOffset(0x40)]
    public Vector4 MaterialColor;

    [FieldOffset(0x50)]
    public Vector4 FogColor;

    [FieldOffset(0x60)]
    public float FogStart;

    [FieldOffset(0x64)]
    public float FogEnd;

    [FieldOffset(0x68)]
    public bool FogEnable;

    [FieldOffset(0x6C)]
    public bool VertexColorEnable;

    [FieldOffset(0x70)]
    public Vector4 SelectedObjectColor;

    [FieldOffset(0x80)]
    public float AlphaDiscard;

    [FieldOffset(0x84)]
    public bool LightmapEnable;
}
