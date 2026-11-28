using System;
using System.Collections.Generic;
using IndustrialPark.Sdl;
using SDL3;

namespace IndustrialPark;

public sealed class SharpMesh : IDisposable
{
    private SdlBuffer vertices;
    private SdlBuffer indices;
    private int indexCount;
    private uint vertexStride;
    private SDL.GPUPrimitiveType topology;
    public List<SharpSubSet> SubSets { get; private set; }
#if DEBUG
    public int VerticesAmount;
#endif

    public static SharpMesh Create<T>(SharpDevice device, T[] vertices, int[] indices, List<SharpSubSet> subsets,
        SDL.GPUPrimitiveType topology = SDL.GPUPrimitiveType.TriangleList) where T : unmanaged =>
        CreateIndexed(device, vertices, indices, subsets, 0, topology);

    public static SharpMesh Create<T>(SharpDevice device, T[] vertices, List<SharpSubSet> subsets,
        SDL.GPUPrimitiveType topology = SDL.GPUPrimitiveType.TriangleStrip) where T : unmanaged
    {
        var mesh = new SharpMesh { SubSets = subsets, topology = topology,
            vertexStride = (uint)System.Runtime.InteropServices.Marshal.SizeOf<T>() };
#if DEBUG
        mesh.VerticesAmount = vertices.Length;
#endif
        mesh.vertices = device.CreateBuffer<T>(vertices, SDL.GPUBufferUsageFlags.Vertex);
        return mesh;
    }

    public static SharpMesh Create<T>(SharpDevice device, T[] vertices, int[] indices,
        SDL.GPUPrimitiveType topology = SDL.GPUPrimitiveType.TriangleList) where T : unmanaged =>
        CreateIndexed(device, vertices, indices, null, indices.Length, topology);

    private static SharpMesh CreateIndexed<T>(SharpDevice device, T[] vertices, int[] indices,
        List<SharpSubSet> subsets, int count, SDL.GPUPrimitiveType topology) where T : unmanaged
    {
        var mesh = new SharpMesh { SubSets = subsets, indexCount = count, topology = topology,
            vertexStride = (uint)System.Runtime.InteropServices.Marshal.SizeOf<T>() };
#if DEBUG
        mesh.VerticesAmount = vertices.Length;
#endif
        try
        {
            mesh.vertices = device.CreateBuffer<T>(vertices, SDL.GPUBufferUsageFlags.Vertex);
            mesh.indices = device.CreateBuffer<int>(indices, SDL.GPUBufferUsageFlags.Index);
            return mesh;
        }
        catch
        {
            mesh.Dispose();
            throw;
        }
    }

    public void Begin(SharpDevice device) { }

    public void Draw(SharpDevice device)
    {
        device.Draw(vertices, indices, indexCount, 0, topology, vertexStride: vertexStride);
#if DEBUG
        SharpRenderer.TotalVerticesDrawn += VerticesAmount;
        SharpRenderer.TotalDrawCalls++;
#endif
    }

    public void Draw(SharpDevice device, int subset)
    {
        var part = SubSets[subset];
        device.SetTexture(device.RenderTextures ? part.DiffuseMap : Program.Renderer.whiteDefault);
        device.Draw(vertices, indices, part.IndexCount, part.StartIndex, topology, vertexStride: vertexStride);
#if DEBUG
        SharpRenderer.TotalDrawCalls++;
#endif
    }

    public void DrawPoints(SharpDevice device, int count = int.MaxValue)
    {
        device.Draw(vertices, indices, Math.Min(count, SubSets[0].IndexCount), 0, SDL.GPUPrimitiveType.PointList,
            vertexStride: vertexStride);
#if DEBUG
        SharpRenderer.TotalDrawCalls++;
#endif
    }

    public void Dispose()
    {
        vertices?.Dispose();
        vertices = null;
        indices?.Dispose();
        indices = null;
    }
}
