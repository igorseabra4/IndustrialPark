using System;
using System.Collections.Generic;
using System.Windows.Forms;
using SDL3;

namespace IndustrialPark.Sdl;

internal readonly record struct SdlSamplerSettings(
    SDL.GPUSamplerAddressMode AddressU, SDL.GPUSamplerAddressMode AddressV,
    bool BorderU = false, bool BorderV = false);

internal sealed class SdlRenderContext : IDisposable
{
    private readonly SdlGraphicsDevice graphics;
    private readonly SdlSceneDevice scene;
    private readonly Dictionary<(string Name, bool BorderU, bool BorderV), SdlShader> shaders = new();
    private readonly Dictionary<(SdlSamplerSettings Settings, int Anisotropy), SdlSampler> samplers = new();
    private string shaderName;
    private string shaderSource;
    private SdlVertexLayout vertexLayout;
    private bool samplesTexture;
    private ISdlUniformBuffer uniform;
    private SdlTexture texture;
    private SdlSamplerSettings samplerSettings = new(SDL.GPUSamplerAddressMode.Repeat, SDL.GPUSamplerAddressMode.Repeat);
    private SDL.GPUCullMode cull = SDL.GPUCullMode.Back;
    private SDL.GPUFillMode fill = SDL.GPUFillMode.Fill;
    private SdlBlendSettings blend = SdlBlendSettings.Opaque;
    private bool depthTest = true;
    private bool depthWrite = true;
    private bool disposed;

    public SdlRenderContext(Control control, bool debug = false, GraphicsBackend backend = GraphicsBackend.Automatic)
    {
        graphics = new SdlGraphicsDevice(control, debug, backend);
        try
        {
            scene = new SdlSceneDevice(graphics);
        }
        catch
        {
            graphics.Dispose();
            throw;
        }
    }

    public bool VSync { get => graphics.VSync; set => graphics.VSync = value; }
    public int Anisotropy { get; set; } = 1;
    public uint Width => graphics.Width;
    public uint Height => graphics.Height;
    public SdlTexture SelectionMask => scene.SelectionMask;
    public SdlSamplerSettings SamplerSettings => samplerSettings;

    public SdlBuffer CreateBuffer<T>(ReadOnlySpan<T> data, SDL.GPUBufferUsageFlags usage) where T : unmanaged =>
        graphics.CreateBuffer(data, usage);

    public SdlTexture CreateTexture(int width, int height, byte[][] mipmaps) =>
        graphics.CreateTexture(width, height, mipmaps);

    public SdlTexture CreateTextureWithGeneratedMipmaps(int width, int height, byte[] pixels) =>
        graphics.CreateTextureWithGeneratedMipmaps(width, height, pixels);

    public bool BeginFrame(SDL.FColor color, bool highQuality) => scene.BeginFrame(color, highQuality);
    public void BeginSelectionMask() => scene.BeginSelectionMask();
    public void EndSelectionMask() => scene.EndSelectionMask();
    public void Present() => scene.Present();

    public void UseShader(string name, string source, SdlVertexLayout layout, ISdlUniformBuffer data, bool samplesTexture = false)
    {
        shaderName = name;
        shaderSource = source;
        vertexLayout = layout;
        uniform = data;
        this.samplesTexture = samplesTexture;
    }

    public void SetTexture(SdlTexture value) => texture = value;
    public void SetSampler(SdlSamplerSettings settings) => samplerSettings = settings;
    public void SetRaster(SDL.GPUCullMode cullMode, SDL.GPUFillMode fillMode) => (cull, fill) = (cullMode, fillMode);
    public void SetBlend(SdlBlendSettings value) => blend = value;
    public void SetDepth(bool test, bool write) => (depthTest, depthWrite) = (test, write);

    public void Draw(SDL.GPUPrimitiveType primitive, SdlBuffer vertices, SdlBuffer indices, uint count, uint first,
        SdlTexture storageTexture = null, uint vertexStride = 0)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (shaderName == null || uniform == null)
            throw new InvalidOperationException("A shader and its uniform data must be selected before drawing.");

        bool borderU = samplesTexture && samplerSettings.BorderU;
        bool borderV = samplesTexture && samplerSettings.BorderV;
        var shaderKey = (shaderName, borderU, borderV);
        if (!shaders.TryGetValue(shaderKey, out var shader))
        {
            shader = graphics.CreateShader(shaderName, shaderSource, borderU, borderV);
            shaders.Add(shaderKey, shader);
        }

        SdlSampler sampler = null;
        if (shader.FragmentResources.NumSamplers != 0)
        {
            if (texture == null)
                throw new InvalidOperationException("The selected shader requires a texture.");
            int anisotropy = Math.Max(1, Anisotropy);
            var samplerKey = (samplerSettings, anisotropy);
            if (!samplers.TryGetValue(samplerKey, out sampler))
            {
                var info = new SDL.GPUSamplerCreateInfo
                {
                    MinFilter = SDL.GPUFilter.Linear,
                    MagFilter = SDL.GPUFilter.Linear,
                    MipmapMode = SDL.GPUSamplerMipmapMode.Linear,
                    AddressModeU = samplerSettings.AddressU,
                    AddressModeV = samplerSettings.AddressV,
                    AddressModeW = SDL.GPUSamplerAddressMode.Repeat,
                    MinLod = 0,
                    MaxLod = float.MaxValue,
                    EnableAnisotropy = anisotropy > 1,
                    MaxAnisotropy = anisotropy
                };
                sampler = graphics.CreateSampler(in info);
                samplers.Add(samplerKey, sampler);
            }
        }
        scene.Draw(shader, vertexLayout, primitive, cull, fill, blend, depthTest, depthWrite,
            vertices, indices, count, first, uniform.Data, texture, sampler, storageTexture, vertexStride);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        scene.Dispose();
        graphics.Dispose();
        disposed = true;
    }
}
