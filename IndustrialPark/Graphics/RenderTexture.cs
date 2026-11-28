using System;
using IndustrialPark.Sdl;

namespace IndustrialPark;

public sealed class RenderTexture : IDisposable
{
    private SdlTexture texture;

    internal SdlTexture Handle => texture ?? throw new ObjectDisposedException(nameof(RenderTexture));
    public bool IsDisposed => texture == null || texture.IsDisposed;
    internal SdlSamplerSettings? SamplerSettings { get; }

    internal RenderTexture(SdlTexture texture, SdlSamplerSettings? samplerSettings)
    {
        this.texture = texture ?? throw new ArgumentNullException(nameof(texture));
        SamplerSettings = samplerSettings;
    }

    public void Dispose()
    {
        texture?.Dispose();
        texture = null;
    }
}
