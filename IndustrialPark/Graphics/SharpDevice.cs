using System;
using System.Windows.Forms;
using IndustrialPark.Sdl;
using SDL3;
using SharpDX;

namespace IndustrialPark;

public sealed class SharpDevice : IDisposable
{
    internal readonly record struct RenderState(SDL.GPUCullMode Cull, SDL.GPUFillMode Fill,
        bool DepthTest, bool DepthWrite, SdlBlendSettings Blend);
    private readonly SdlRenderContext context;
    private SDL.GPUCullMode cull = SDL.GPUCullMode.Back;
    private SDL.GPUFillMode fill = SDL.GPUFillMode.Fill;
    private SDL.GPUCullMode normalCull = SDL.GPUCullMode.Back;
    private SDL.GPUFillMode normalFill = SDL.GPUFillMode.Fill;
    private bool depthTest = true;
    private bool depthWrite = true;
    private SdlBlendSettings blend = SdlBlendSettings.Opaque;
    private bool disposed;

    public Control Control { get; }
    public bool MustResize { get; private set; }
    public bool RenderTextures = true;
    public bool currentMode { get; private set; } = true;
    public bool VSync { get => context.VSync; set => context.VSync = value; }
    public int AnisotropicFiltering { get => context.Anisotropy; set => context.Anisotropy = value; }

    public SharpDevice(Control control, bool debug = false, GraphicsBackend backend = GraphicsBackend.Automatic)
    {
        Control = control ?? throw new ArgumentNullException(nameof(control));
        context = new SdlRenderContext(control, debug, backend);
        Control.Resize += OnResize;
    }

    private void OnResize(object sender, EventArgs e) => MustResize = true;
    public void Resize() => MustResize = false;
    public void SetGraphicsMode(bool value) => currentMode = value;

    internal SdlBuffer CreateBuffer<T>(ReadOnlySpan<T> data, SDL.GPUBufferUsageFlags usage) where T : unmanaged =>
        context.CreateBuffer(data, usage);

    public RenderVertexBuffer CreateVertexBuffer<T>(T[] data) where T : unmanaged =>
        new(context.CreateBuffer<T>(data, SDL.GPUBufferUsageFlags.Vertex));

    internal RenderTexture CreateTexture(int width, int height, byte[][] mipmaps, SdlSamplerSettings? settings = null) =>
        new(context.CreateTexture(width, height, mipmaps), settings);

    internal RenderTexture CreateGeneratedTexture(int width, int height, byte[] pixels) =>
        new(context.CreateTextureWithGeneratedMipmaps(width, height, pixels), null);

    internal bool BeginFrame(Color4 color) =>
        context.BeginFrame(new SDL.FColor { R = color.Red, G = color.Green, B = color.Blue, A = color.Alpha }, currentMode);

    internal void BeginSelectionMask() => context.BeginSelectionMask();
    internal void EndSelectionMask() => context.EndSelectionMask();
    internal SdlTexture SelectionMask => context.SelectionMask;
    public void Present() => context.Present();

    internal void UseShader(string name, string source, SdlVertexLayout layout, ISdlUniformBuffer uniform, bool textured = false) =>
        context.UseShader(name, source, layout, uniform, textured);

    public void SetTexture(RenderTexture texture) => context.SetTexture(texture.Handle);
    internal SdlSamplerSettings SamplerSettings => context.SamplerSettings;
    internal void SetSampler(SdlSamplerSettings settings) => context.SetSampler(settings);
    public void SetSamplerForTexture(RenderTexture texture)
    {
        if (texture.SamplerSettings is SdlSamplerSettings settings)
            context.SetSampler(settings);
    }

    internal void Draw(SdlBuffer vertices, SdlBuffer indices, int count, int first, SDL.GPUPrimitiveType topology,
        SdlTexture storageTexture = null, uint vertexStride = 0)
    {
        if (count < 0 || first < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (topology is not (SDL.GPUPrimitiveType.TriangleList or SDL.GPUPrimitiveType.TriangleStrip or
            SDL.GPUPrimitiveType.LineList or SDL.GPUPrimitiveType.LineStrip or SDL.GPUPrimitiveType.PointList))
            throw new NotSupportedException($"Unsupported primitive topology {topology}.");
        context.Draw(topology, vertices, indices, (uint)count, (uint)first, storageTexture, vertexStride);
    }

    public void SetNormalCullMode(SDL.GPUCullMode mode)
    {
        if (mode is not (SDL.GPUCullMode.None or SDL.GPUCullMode.Front or SDL.GPUCullMode.Back))
            throw new NotSupportedException($"Unsupported cull mode {mode}.");
        normalCull = mode;
    }
    public void SetCullModeDefault() => cull = normalCull;
    public void SetCullModeNormal() => cull = SDL.GPUCullMode.Back;
    public void SetCullModeReverse() => cull = SDL.GPUCullMode.Front;
    public void SetCullModeNone() => cull = SDL.GPUCullMode.None;
    public void SetNormalFillMode(SDL.GPUFillMode mode)
    {
        if (mode is not (SDL.GPUFillMode.Fill or SDL.GPUFillMode.Line))
            throw new NotSupportedException($"Unsupported fill mode {mode}.");
        normalFill = mode;
    }
    public void SetFillModeDefault() => fill = normalFill;
    public void SetFillModeSolid() => fill = SDL.GPUFillMode.Fill;
    public void SetFillModeWireframe() => fill = SDL.GPUFillMode.Line;
    public SDL.GPUFillMode GetFillMode() => normalFill;

    public void ApplyRasterState() => context.SetRaster(cull, fill);

    public void SetDefaultDepthState() => (depthTest, depthWrite) = (true, true);
    public void SetDepthStateNone() => (depthTest, depthWrite) = (false, false);
    public void DisableDepthBufferWrite() => (depthTest, depthWrite) = (true, false);
    public void SetDefaultBlendState() => blend = SdlBlendSettings.Opaque;
    public void SetBlendStateAlphaBlend() => blend = new(true, SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.SrcAlpha,
        SDL.GPUBlendFactor.OneMinusSrcAlpha, SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.One, SDL.GPUBlendFactor.OneMinusSrcAlpha);
    public void SetBlendStateAdditive() => blend = new(true, SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.SrcAlpha,
        SDL.GPUBlendFactor.One, SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.SrcAlpha, SDL.GPUBlendFactor.One);

    public void SetBlend(SDL.GPUBlendFactor source, SDL.GPUBlendFactor destination)
    {
        ValidateBlendFactor(source);
        ValidateBlendFactor(destination);
        blend = new(true, SDL.GPUBlendOp.Add, source, destination,
            SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.One, SDL.GPUBlendFactor.Zero);
    }

    private static void ValidateBlendFactor(SDL.GPUBlendFactor factor)
    {
        if (factor is not (SDL.GPUBlendFactor.Zero or SDL.GPUBlendFactor.One or
            SDL.GPUBlendFactor.SrcColor or SDL.GPUBlendFactor.OneMinusSrcColor or
            SDL.GPUBlendFactor.DstColor or SDL.GPUBlendFactor.OneMinusDstColor or
            SDL.GPUBlendFactor.SrcAlpha or SDL.GPUBlendFactor.OneMinusSrcAlpha or
            SDL.GPUBlendFactor.DstAlpha or SDL.GPUBlendFactor.OneMinusDstAlpha or SDL.GPUBlendFactor.SrcAlphaSaturate))
            throw new NotSupportedException($"Unsupported blend factor {factor}.");
    }

    public void UpdateAllStates()
    {
        context.SetBlend(blend);
        context.SetDepth(depthTest, depthWrite);
    }

    internal RenderState CaptureState() => new(cull, fill, depthTest, depthWrite, blend);

    internal void RestoreState(RenderState state)
    {
        (cull, fill, depthTest, depthWrite, blend) =
            (state.Cull, state.Fill, state.DepthTest, state.DepthWrite, state.Blend);
        ApplyRasterState();
        UpdateAllStates();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Control.Resize -= OnResize;
        context.Dispose();
        disposed = true;
    }
}
