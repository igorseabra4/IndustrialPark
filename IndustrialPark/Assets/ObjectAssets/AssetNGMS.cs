using HipHopFile;
using SharpDX;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;

namespace IndustrialPark.Assets;

public class NavigationMeshTriangle : GenericAssetDataContainer
{
    public byte A { get; set; }
    public byte B { get; set; }
    public byte C { get; set; }
    public byte Flags { get; set; }

    public NavigationMeshTriangle()
    {
    }

    public NavigationMeshTriangle(EndianBinaryReader reader)
    {
        A = reader.ReadByte();
        B = reader.ReadByte();
        C = reader.ReadByte();
        Flags = reader.ReadByte();
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        writer.Write(A);
        writer.Write(B);
        writer.Write(C);
        writer.Write(Flags);
    }

    public override string ToString() => $"{A}, {B}, {C}, {Flags}";
}

public class NavigationMeshExit : GenericAssetDataContainer
{
    public int ExitTriangleIndex { get; set; }
    public int DestinationTriangleIndex { get; set; }
    public int NeighborMeshIndex { get; set; }

    public NavigationMeshExit()
    {
    }

    public NavigationMeshExit(EndianBinaryReader reader)
    {
        ExitTriangleIndex = reader.ReadInt32();
        DestinationTriangleIndex = reader.ReadInt32();
        NeighborMeshIndex = reader.ReadInt32();
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        writer.Write(ExitTriangleIndex);
        writer.Write(DestinationTriangleIndex);
        writer.Write(NeighborMeshIndex);
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public class NavigationMeshSubMesh
{
    private readonly uint[] pointers = new uint[8];
    private readonly byte[][] padding = new byte[5][];
    private uint runtimeFlags;
    private int exitCount;
    private int vertexCount;
    private int triangleCount;
    private int objectCount;

    [ReadOnly(true)]
    public byte[] PortalLookup { get; private set; }
    [ReadOnly(true)]
    public byte[] Portals { get; private set; }
    [ReadOnly(true)]
    public float[] EdgeShifts { get; private set; }
    [ReadOnly(true)]
    public NavigationMeshExit[] Exits { get; private set; }
    [Browsable(false)]
    public int ExitCount => Exits.Length;
    [ReadOnly(true)]
    public WireVector[] Vertices { get; private set; }
    [ReadOnly(true)]
    public NavigationMeshTriangle[] Triangles { get; private set; }
    public AssetID[] Objects { get; private set; }
    [ReadOnly(true)]
    public byte[] LevelTwoRouteExits { get; private set; }

    public NavigationMeshSubMesh()
    {
    }

    public NavigationMeshSubMesh(EndianBinaryReader reader, bool hasRuntimeFlags)
    {
        pointers[0] = reader.ReadUInt32();
        pointers[1] = reader.ReadUInt32();
        pointers[2] = reader.ReadUInt32();
        pointers[3] = reader.ReadUInt32();
        exitCount = reader.ReadCount();
        pointers[4] = reader.ReadUInt32();
        vertexCount = reader.ReadCount();
        pointers[5] = reader.ReadUInt32();
        triangleCount = reader.ReadCount();
        pointers[6] = reader.ReadUInt32();
        objectCount = reader.ReadCount();
        pointers[7] = reader.ReadUInt32();
        if (hasRuntimeFlags)
            runtimeFlags = reader.ReadUInt32();
    }

    internal void ReadData(EndianBinaryReader reader, long start, long end, int subMeshCount)
    {
        long lookupCount = ((long)triangleCount * triangleCount + 3) / 4;
        reader.RequireBytes(end, lookupCount);
        PortalLookup = reader.ReadBytes(checked((int)lookupCount));

        reader.RequireBytes(end, (long)triangleCount * 3);
        Portals = reader.ReadBytes(checked(triangleCount * 3));

        padding[0] = triangleCount > 0 ? reader.ReadPadding(start, end) : Array.Empty<byte>();
        reader.RequireBytes(end, (long)triangleCount * 3 * sizeof(float));
        EdgeShifts = new float[checked(triangleCount * 3)];
        for (int i = 0; i < EdgeShifts.Length; i++)
            EdgeShifts[i] = reader.ReadSingle();

        padding[1] = exitCount > 0 ? reader.ReadPadding(start, end) : Array.Empty<byte>();
        reader.RequireBytes(end, (long)exitCount * 3 * sizeof(int));
        Exits = new NavigationMeshExit[exitCount];
        for (int i = 0; i < Exits.Length; i++)
            Exits[i] = new NavigationMeshExit(reader);

        padding[2] = vertexCount > 0 ? reader.ReadPadding(start, end) : Array.Empty<byte>();
        reader.RequireBytes(end, (long)vertexCount * 3 * sizeof(float));
        Vertices = new WireVector[vertexCount];
        for (int i = 0; i < Vertices.Length; i++)
            Vertices[i] = new WireVector(reader);

        padding[3] = triangleCount > 0 ? reader.ReadPadding(start, end) : Array.Empty<byte>();
        reader.RequireBytes(end, (long)triangleCount * 4);
        Triangles = new NavigationMeshTriangle[triangleCount];
        for (int i = 0; i < Triangles.Length; i++)
            Triangles[i] = new NavigationMeshTriangle(reader);

        padding[4] = objectCount > 0 ? reader.ReadPadding(start, end) : Array.Empty<byte>();
        reader.RequireBytes(end, (long)objectCount * sizeof(uint));
        Objects = new AssetID[objectCount];
        for (int i = 0; i < Objects.Length; i++)
            Objects[i] = reader.ReadUInt32();

        reader.RequireBytes(end, subMeshCount);
        LevelTwoRouteExits = reader.ReadBytes(subMeshCount);
    }

    internal void WriteHeader(EndianBinaryWriter writer, bool hasRuntimeFlags)
    {
        writer.Write(pointers[0]);
        writer.Write(pointers[1]);
        writer.Write(pointers[2]);
        writer.Write(pointers[3]);
        writer.Write(Exits.Length);
        writer.Write(pointers[4]);
        writer.Write(Vertices.Length);
        writer.Write(pointers[5]);
        writer.Write(Triangles.Length);
        writer.Write(pointers[6]);
        writer.Write(Objects.Length);
        writer.Write(pointers[7]);
        if (hasRuntimeFlags)
            writer.Write(runtimeFlags);
    }

    internal void WriteData(EndianBinaryWriter writer, long start, int subMeshCount)
    {
        int triangleCount = Triangles.Length;
        if (PortalLookup.Length != ((long)triangleCount * triangleCount + 3) / 4 ||
            Portals.Length != (long)triangleCount * 3 ||
            EdgeShifts.Length != (long)triangleCount * 3 ||
            LevelTwoRouteExits.Length != subMeshCount)
            throw new InvalidDataException("Navigation mesh routing data does not match the mesh counts.");

        writer.Write(PortalLookup);
        writer.Write(Portals);
        writer.WritePadding(start, EdgeShifts.Length, padding[0]);
        foreach (float shift in EdgeShifts)
            writer.Write(shift);
        writer.WritePadding(start, Exits.Length, padding[1]);
        foreach (var exit in Exits)
            exit.Serialize(writer);
        writer.WritePadding(start, Vertices.Length, padding[2]);
        foreach (var vertex in Vertices)
            vertex.Serialize(writer);
        writer.WritePadding(start, Triangles.Length, padding[3]);
        foreach (var triangle in Triangles)
            triangle.Serialize(writer);
        writer.WritePadding(start, Objects.Length, padding[4]);
        foreach (var obj in Objects)
            writer.Write(obj);
        writer.Write(LevelTwoRouteExits);
    }

    public override string ToString() =>
        $"{Vertices.Length} vertices, {Triangles.Length} triangles, {Exits.Length} exits";
}

public class AssetNGMS : BaseAsset, IRenderableAsset, IClickableAsset, IDisposableAsset
{
    private uint subMeshesPointer;
    private uint circleListPointer;
    private byte[] trailingBytes;

    [Category("Navigation Mesh"), Editor(typeof(AssetPropertyCollectionEditor), typeof(UITypeEditor))]
    [AssetPropertyCollectionOptions(allowAdd: false, allowRemove: false, allowCopy: false, allowReorder: false)]
    public NavigationMeshSubMesh[] SubMeshes { get; set; }

    public AssetNGMS(Section_AHDR AHDR, EndianBinaryReader reader) : base(AHDR, reader)
    {
        long start = reader.BaseStream.Position - 8;
        int length = AHDR.data.Length > 0 ? AHDR.data.Length : checked((int)reader.BaseStream.Length);
        long end = start + length - _links.Length * Link.sizeOfStruct;
        ReadSubMeshes(reader, start, end);
    }

    private void ReadSubMeshes(EndianBinaryReader reader, long start, long end)
    {
        bool v2 = game > Game.Incredibles;
        reader.RequireBytes(end, (v2 ? 3 : 2) * sizeof(int));
        int count = reader.ReadCount();
        subMeshesPointer = reader.ReadUInt32();
        if (v2)
            circleListPointer = reader.ReadUInt32();

        reader.RequireBytes(end, (long)count * (v2 ? 52 : 48));
        SubMeshes = new NavigationMeshSubMesh[count];
        for (int i = 0; i < count; i++)
            SubMeshes[i] = new NavigationMeshSubMesh(reader, v2);
        foreach (var subMesh in SubMeshes)
            subMesh.ReadData(reader, start, end, count);
        trailingBytes = reader.ReadBytes(checked((int)(end - reader.BaseStream.Position)));
    }

    public override void Serialize(EndianBinaryWriter writer)
    {
        long start = writer.BaseStream.Position;
        base.Serialize(writer);
        writer.Write(SubMeshes.Length);
        writer.Write(subMeshesPointer);
        bool v2 = game > Game.Incredibles;
        if (v2)
            writer.Write(circleListPointer);
        foreach (var subMesh in SubMeshes)
            subMesh.WriteHeader(writer, v2);
        foreach (var subMesh in SubMeshes)
            subMesh.WriteData(writer, start, SubMeshes.Length);
        writer.Write(trailingBytes);
        SerializeLinks(writer);
    }

    public static bool dontRender = false;
    private SharpMesh mesh;
    private BoundingBox boundingBox;
    private List<WireVector> vertices = new();
    private List<int> indices = new();
    private RenderData.UvAnimRenderData renderData;

    [Browsable(false)]
    public bool SpecialBlendMode(SharpRenderer renderer) => true;

    public void CalculateTransformation(SharpRenderer renderer)
    {
        var coloredVertices = new List<VertexColoredTextured>();
        var newVertices = new List<WireVector>();
        var newIndices = new List<int>();
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);

        foreach (var subMesh in SubMeshes)
        {
            int offset = newVertices.Count;
            foreach (var vertex in subMesh.Vertices)
            {
                Vector3 position = vertex;
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
                newVertices.Add(position);
                coloredVertices.Add(new VertexColoredTextured(position, Vector2.Zero, Color.White));
            }
            foreach (var triangle in subMesh.Triangles)
            {
                if (triangle.A >= subMesh.Vertices.Length || triangle.B >= subMesh.Vertices.Length ||
                    triangle.C >= subMesh.Vertices.Length)
                    throw new InvalidDataException("Navigation mesh triangle references a missing vertex.");
                newIndices.Add(offset + triangle.A);
                newIndices.Add(offset + triangle.B);
                newIndices.Add(offset + triangle.C);
            }
        }

        Dispose();
        vertices = newVertices;
        indices = newIndices;
        boundingBox = vertices.Count == 0 ? new BoundingBox() : new BoundingBox(min, max);
        if (indices.Count != 0)
            mesh = SharpMesh.Create(renderer.device, coloredVertices.ToArray(), indices.ToArray(),
                new List<SharpSubSet> { new SharpSubSet(0, indices.Count, renderer.whiteDefault) },
                SharpDX.Direct3D.PrimitiveTopology.TriangleList);
    }

    public float GetDistanceFrom(Vector3 position) => Vector3.Distance(position, boundingBox.Center);

    public bool ShouldDraw(SharpRenderer renderer) =>
        (mesh != null) && (isSelected || (!dontRender && !isInvisible)) && renderer.frustum.Intersects(ref boundingBox);

    public void Draw(SharpRenderer renderer)
    {
        if (mesh == null)
            return;
        renderData.worldViewProjection = renderer.viewProjection;
        renderData.UvAnimOffset = Vector4.Zero;
        renderData.Color = isSelected ? renderer.selectedObjectColor : Vector4.One;
        renderData.Color.W = 0.5f;
        renderer.tintedBuffer.UpdateValue(renderData);
        renderer.device.DeviceContext.VertexShader.SetConstantBuffer(0, renderer.tintedBuffer.Buffer);
        renderer.tintedShader.Apply();
        renderer.device.SetBlendStateAlphaBlend();
        renderer.device.UpdateAllStates();
        renderer.device.DrawOverlayMesh(mesh, renderer.WireframeWidgets && !renderer.isDrawingSelectionMask && !isSelected);
    }

    public float? GetIntersectionPosition(SharpRenderer renderer, Ray ray)
    {
        if (!ShouldDraw(renderer) || !ray.Intersects(ref boundingBox))
            return null;
        float? closest = null;
        for (int i = 0; i < indices.Count; i += 3)
        {
            Vector3 a = vertices[indices[i]];
            Vector3 b = vertices[indices[i + 1]];
            Vector3 c = vertices[indices[i + 2]];
            if (ray.Intersects(ref a, ref b, ref c, out float distance) && (closest == null || distance < closest))
                closest = distance;
        }
        return closest;
    }

    public void Dispose()
    {
        if (mesh == null)
            return;
        RenderWareModelFile.completeMeshList.Remove(mesh);
        mesh.Dispose();
        mesh = null;
    }

    public BoundingBox GetBoundingBox() => boundingBox;

    [Browsable(false)]
    public AssetSingle PositionX { get => 0; set { } }
    [Browsable(false)]
    public AssetSingle PositionY { get => 0; set { } }
    [Browsable(false)]
    public AssetSingle PositionZ { get => 0; set { } }
}
