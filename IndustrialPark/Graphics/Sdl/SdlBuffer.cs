using System;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class SdlBuffer : IDisposable
{
    private readonly SdlGraphicsDevice owner;
    private IntPtr buffer;

    public IntPtr Handle => buffer != IntPtr.Zero
        ? buffer
        : throw new ObjectDisposedException(nameof(SdlBuffer));
    public uint Size { get; }

    private SdlBuffer(SdlGraphicsDevice owner, uint size, SDL.GPUBufferUsageFlags usage)
    {
        this.owner = owner;
        Size = size;
        var info = new SDL.GPUBufferCreateInfo { Usage = usage, Size = Math.Max(size, 4) };
        buffer = SDL.CreateGPUBuffer(owner.Device, in info);
        if (buffer == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to create SDL GPU buffer: {SDL.GetError()}");
    }

    internal static unsafe SdlBuffer Create<T>(SdlGraphicsDevice owner, ReadOnlySpan<T> data,
        SDL.GPUBufferUsageFlags usage) where T : unmanaged
    {
        uint size = checked((uint)(data.Length * (long)sizeof(T)));
        var result = new SdlBuffer(owner, size, usage);
        try
        {
            if (size != 0)
                result.Upload(data);
            owner.RegisterBuffer(result);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private unsafe void Upload<T>(ReadOnlySpan<T> data) where T : unmanaged
    {
        var info = new SDL.GPUTransferBufferCreateInfo
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = Size
        };
        IntPtr transfer = SDL.CreateGPUTransferBuffer(owner.Device, in info);
        if (transfer == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to create SDL upload buffer: {SDL.GetError()}");
        try
        {
            IntPtr mapped = SDL.MapGPUTransferBuffer(owner.Device, transfer, false);
            if (mapped == IntPtr.Zero)
                throw new InvalidOperationException($"Unable to map SDL upload buffer: {SDL.GetError()}");
            try
            {
                fixed (T* source = data)
                    System.Buffer.MemoryCopy(source, (void*)mapped, Size, Size);
            }
            finally
            {
                SDL.UnmapGPUTransferBuffer(owner.Device, transfer);
            }

            IntPtr command = SDL.AcquireGPUCommandBuffer(owner.Device);
            if (command == IntPtr.Zero)
                throw new InvalidOperationException($"Unable to acquire SDL upload command buffer: {SDL.GetError()}");
            try
            {
                IntPtr pass = SDL.BeginGPUCopyPass(command);
                if (pass == IntPtr.Zero)
                    throw new InvalidOperationException($"Unable to begin SDL upload pass: {SDL.GetError()}");
                var location = new SDL.GPUTransferBufferLocation { TransferBuffer = transfer };
                var destination = new SDL.GPUBufferRegion { Buffer = buffer, Size = Size };
                SDL.UploadToGPUBuffer(pass, in location, in destination, false);
                SDL.EndGPUCopyPass(pass);
                IntPtr submitted = command;
                command = IntPtr.Zero;
                if (!SDL.SubmitGPUCommandBuffer(submitted))
                    throw new InvalidOperationException($"Unable to submit SDL upload: {SDL.GetError()}");
            }
            finally
            {
                if (command != IntPtr.Zero)
                    SDL.CancelGPUCommandBuffer(command);
            }
        }
        finally
        {
            SDL.ReleaseGPUTransferBuffer(owner.Device, transfer);
        }
    }

    public void Dispose()
    {
        if (buffer == IntPtr.Zero)
            return;
        owner.CheckThread();
        SDL.ReleaseGPUBuffer(owner.Device, buffer);
        buffer = IntPtr.Zero;
        owner.UnregisterBuffer(this);
    }
}
