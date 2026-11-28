using System;
using System.Runtime.InteropServices;

namespace IndustrialPark.Sdl;

internal interface ISdlUniformBuffer
{
    ReadOnlySpan<byte> Data { get; }
}

// T must have the same in-memory layout as its shader constant buffer.
internal sealed class SdlRawUniformBuffer<T> : ISdlUniformBuffer, IDisposable where T : unmanaged
{
    private byte[] data;

    public ReadOnlySpan<byte> Data => data != null
        ? data
        : throw new ObjectDisposedException(nameof(SdlRawUniformBuffer<T>));

    public unsafe SdlRawUniformBuffer() => data = new byte[(sizeof(T) + 15) & ~15];

    public void Update(in T value)
    {
        ObjectDisposedException.ThrowIf(data == null, this);
        MemoryMarshal.Write(data.AsSpan(), in value);
    }

    public void Dispose() => data = null;
}

internal sealed class SdlUniformBuffer<T> : ISdlUniformBuffer, IDisposable where T : struct
{
    private IntPtr data;
    private readonly int size;
    private bool initialized;

    public unsafe ReadOnlySpan<byte> Data => data != IntPtr.Zero
        ? new ReadOnlySpan<byte>((void*)data, size)
        : throw new ObjectDisposedException(nameof(SdlUniformBuffer<T>));

    public unsafe SdlUniformBuffer()
    {
        size = checked((Marshal.SizeOf<T>() + 15) & ~15);
        data = Marshal.AllocHGlobal(size);
        new Span<byte>((void*)data, size).Clear();
    }

    public void Update(T value)
    {
        ObjectDisposedException.ThrowIf(data == IntPtr.Zero, this);
        Marshal.StructureToPtr(value, data, initialized);
        initialized = true;
    }

    public void Dispose()
    {
        if (data == IntPtr.Zero)
            return;
        if (initialized)
            Marshal.DestroyStructure<T>(data);
        Marshal.FreeHGlobal(data);
        data = IntPtr.Zero;
    }
}
