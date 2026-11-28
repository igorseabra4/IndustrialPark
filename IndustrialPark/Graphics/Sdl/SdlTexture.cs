using System;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class SdlTexture : IDisposable
{
    private readonly SdlGraphicsDevice owner;
    private IntPtr texture;

    public IntPtr Handle => texture != IntPtr.Zero
        ? texture
        : throw new ObjectDisposedException(nameof(SdlTexture));
    public int Width { get; }
    public int Height { get; }
    public int MipCount { get; }
    public bool IsDisposed => texture == IntPtr.Zero;

    private SdlTexture(SdlGraphicsDevice owner, int width, int height, int mipCount,
        SDL.GPUTextureFormat format, SDL.GPUTextureUsageFlags usage)
    {
        this.owner = owner;
        Width = width;
        Height = height;
        MipCount = mipCount;
        var info = new SDL.GPUTextureCreateInfo
        {
            Type = SDL.GPUTextureType.TextureType2D,
            Format = format,
            Usage = usage,
            Width = (uint)width,
            Height = (uint)height,
            LayerCountOrDepth = 1,
            NumLevels = (uint)mipCount,
            SampleCount = SDL.GPUSampleCount.SampleCount1
        };
        texture = SDL.CreateGPUTexture(owner.Device, in info);
        if (texture == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to create SDL texture: {SDL.GetError()}");
    }

    internal static SdlTexture Create(SdlGraphicsDevice owner, int width, int height, byte[][] mipmaps)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width), "Texture width must be positive.");
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height), "Texture height must be positive.");
        ArgumentNullException.ThrowIfNull(mipmaps);
        int maxLevels = 1 + (int)Math.Log2(Math.Max(width, height));
        if (mipmaps.Length == 0 || mipmaps.Length > maxLevels)
            throw new ArgumentException("Invalid mipmap count.", nameof(mipmaps));
        for (int i = 0; i < mipmaps.Length; i++)
        {
            int mipWidth = Math.Max(1, width >> i);
            int mipHeight = Math.Max(1, height >> i);
            long expectedSize = checked((long)mipWidth * mipHeight * 4);
            if (mipmaps[i] == null || mipmaps[i].LongLength != expectedSize)
                throw new ArgumentException($"Mipmap {i} does not contain {expectedSize} BGRA bytes.", nameof(mipmaps));
        }

        var result = new SdlTexture(owner, width, height, mipmaps.Length,
            SDL.GPUTextureFormat.B8G8R8A8Unorm, SDL.GPUTextureUsageFlags.Sampler);
        try
        {
            result.Upload(mipmaps);
            owner.RegisterTexture(result);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    internal static SdlTexture CreateTarget(SdlGraphicsDevice owner, int width, int height,
        SDL.GPUTextureFormat format, SDL.GPUTextureUsageFlags usage)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (!SDL.GPUTextureSupportsFormat(owner.Device, format, SDL.GPUTextureType.TextureType2D, usage))
            throw new NotSupportedException($"SDL GPU does not support texture format {format} with usage {usage}.");
        var result = new SdlTexture(owner, width, height, 1, format, usage);
        owner.RegisterTexture(result);
        return result;
    }

    internal static SdlTexture CreateWithGeneratedMipmaps(SdlGraphicsDevice owner, int width, int height, byte[] pixels)
    {
        if (width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.LongLength != checked((long)width * height * 4))
            throw new ArgumentException("The pixel data does not match the BGRA texture dimensions.", nameof(pixels));
        int levels = 1 + (int)Math.Log2(Math.Max(width, height));
        var result = new SdlTexture(owner, width, height, levels, SDL.GPUTextureFormat.B8G8R8A8Unorm,
            SDL.GPUTextureUsageFlags.Sampler | SDL.GPUTextureUsageFlags.ColorTarget);
        try
        {
            result.Upload([pixels]);
            if (levels > 1)
            {
                IntPtr command = SDL.AcquireGPUCommandBuffer(owner.Device);
                if (command == IntPtr.Zero)
                    throw new InvalidOperationException($"Unable to acquire SDL mipmap command: {SDL.GetError()}");
                SDL.GenerateMipmapsForGPUTexture(command, result.Handle);
                if (!SDL.SubmitGPUCommandBuffer(command))
                    throw new InvalidOperationException($"Unable to submit SDL mipmap command: {SDL.GetError()}");
            }
            owner.RegisterTexture(result);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private unsafe void Upload(byte[][] mipmaps)
    {
        var offsets = new uint[mipmaps.Length];
        var pitches = new uint[mipmaps.Length];
        long length = 0;
        for (int i = 0; i < mipmaps.Length; i++)
        {
            int width = Math.Max(1, Width >> i);
            int height = Math.Max(1, Height >> i);
            length = (length + 511) & ~511L;
            offsets[i] = checked((uint)length);
            pitches[i] = checked((uint)(((long)width * 4 + 255) & ~255L));
            length = checked(length + (long)pitches[i] * height);
        }

        var info = new SDL.GPUTransferBufferCreateInfo
        {
            Usage = SDL.GPUTransferBufferUsage.Upload,
            Size = checked((uint)length)
        };
        IntPtr transfer = SDL.CreateGPUTransferBuffer(owner.Device, in info);
        if (transfer == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to create SDL texture upload buffer: {SDL.GetError()}");
        try
        {
            IntPtr mapped = SDL.MapGPUTransferBuffer(owner.Device, transfer, false);
            if (mapped == IntPtr.Zero)
                throw new InvalidOperationException($"Unable to map SDL texture upload buffer: {SDL.GetError()}");
            try
            {
                for (int i = 0; i < mipmaps.Length; i++)
                {
                    int rowBytes = checked(Math.Max(1, Width >> i) * 4);
                    int height = Math.Max(1, Height >> i);
                    fixed (byte* source = mipmaps[i])
                        for (int row = 0; row < height; row++)
                            System.Buffer.MemoryCopy(source + (long)row * rowBytes,
                                (byte*)mapped + offsets[i] + (long)row * pitches[i], rowBytes, rowBytes);
                }
            }
            finally
            {
                SDL.UnmapGPUTransferBuffer(owner.Device, transfer);
            }

            IntPtr command = SDL.AcquireGPUCommandBuffer(owner.Device);
            if (command == IntPtr.Zero)
                throw new InvalidOperationException($"Unable to acquire SDL texture upload command: {SDL.GetError()}");
            try
            {
                IntPtr pass = SDL.BeginGPUCopyPass(command);
                if (pass == IntPtr.Zero)
                    throw new InvalidOperationException($"Unable to begin SDL texture upload pass: {SDL.GetError()}");
                for (int i = 0; i < mipmaps.Length; i++)
                {
                    var source = new SDL.GPUTextureTransferInfo
                    {
                        TransferBuffer = transfer,
                        Offset = offsets[i],
                        PixelsPerRow = pitches[i] / 4
                    };
                    var destination = new SDL.GPUTextureRegion
                    {
                        Texture = texture,
                        MipLevel = (uint)i,
                        W = (uint)Math.Max(1, Width >> i),
                        H = (uint)Math.Max(1, Height >> i),
                        D = 1
                    };
                    SDL.UploadToGPUTexture(pass, in source, in destination, false);
                }
                SDL.EndGPUCopyPass(pass);
                IntPtr submitted = command;
                command = IntPtr.Zero;
                if (!SDL.SubmitGPUCommandBuffer(submitted))
                    throw new InvalidOperationException($"Unable to submit SDL texture upload: {SDL.GetError()}");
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
        if (texture == IntPtr.Zero)
            return;
        owner.CheckThread();
        SDL.ReleaseGPUTexture(owner.Device, texture);
        texture = IntPtr.Zero;
        owner.UnregisterTexture(this);
    }
}
