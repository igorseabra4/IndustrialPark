using System;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class SdlSampler : IDisposable
{
    private readonly SdlGraphicsDevice owner;
    private IntPtr sampler;
    public bool Anisotropic { get; }
    public SDL.GPUSamplerAddressMode AddressU { get; }
    public SDL.GPUSamplerAddressMode AddressV { get; }
    public bool LinearFiltering { get; }

    public IntPtr Handle => sampler != IntPtr.Zero
        ? sampler
        : throw new ObjectDisposedException(nameof(SdlSampler));

    internal SdlSampler(SdlGraphicsDevice owner, in SDL.GPUSamplerCreateInfo info)
    {
        this.owner = owner;
        Anisotropic = info.EnableAnisotropy;
        AddressU = info.AddressModeU;
        AddressV = info.AddressModeV;
        LinearFiltering = info.MinFilter == SDL.GPUFilter.Linear && info.MagFilter == SDL.GPUFilter.Linear
            && info.MipmapMode == SDL.GPUSamplerMipmapMode.Linear;
        sampler = SDL.CreateGPUSampler(owner.Device, in info);
        if (sampler == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to create SDL sampler: {SDL.GetError()}");
    }

    public void Dispose()
    {
        if (sampler == IntPtr.Zero)
            return;
        owner.CheckThread();
        SDL.ReleaseGPUSampler(owner.Device, sampler);
        sampler = IntPtr.Zero;
        owner.UnregisterSampler(this);
    }
}
