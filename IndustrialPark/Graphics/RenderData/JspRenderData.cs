using SharpDX;
using System.Runtime.InteropServices;

namespace IndustrialPark.RenderData;

[StructLayout(LayoutKind.Explicit, Size = 0x80)]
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
    private int fogEnable;

    [FieldOffset(0x6C)]
    private int vertexColorEnable;

    [FieldOffset(0x70)]
    public Vector4 SelectedObjectColor;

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
}
