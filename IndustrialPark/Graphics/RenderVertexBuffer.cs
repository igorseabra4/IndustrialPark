using System;
using IndustrialPark.Sdl;

namespace IndustrialPark;

public sealed class RenderVertexBuffer : IDisposable
{
    private SdlBuffer buffer;

    internal SdlBuffer Handle => buffer ?? throw new ObjectDisposedException(nameof(RenderVertexBuffer));

    internal RenderVertexBuffer(SdlBuffer buffer) => this.buffer = buffer;

    public void Dispose()
    {
        buffer?.Dispose();
        buffer = null;
    }
}
