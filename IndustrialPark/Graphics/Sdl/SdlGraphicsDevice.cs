using System;
using System.Collections.Generic;
using System.Windows.Forms;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class GraphicsBackendException(string message) : InvalidOperationException(message);

internal sealed class SdlGraphicsDevice : IDisposable
{
    private readonly int ownerThread = Environment.CurrentManagedThreadId;
    private readonly Control control;
    private readonly SdlShaderCompiler shaderCompiler;
    private IntPtr window;
    private IntPtr device;
    private IntPtr commandBuffer;
    private IntPtr renderPass;
    private bool videoInitialized;
    private bool windowClaimed;
    private bool disposed;
    private bool vsync = true;
    private readonly HashSet<SdlBuffer> buffers = new();
    private readonly HashSet<SdlTexture> textures = new();
    private readonly HashSet<SdlShader> shaders = new();
    private readonly HashSet<SdlPipeline> pipelines = new();
    private readonly HashSet<SdlSampler> samplers = new();

    public IntPtr Device => device;
    public IntPtr CommandBuffer => commandBuffer;
    public IntPtr RenderPass => renderPass;
    public IntPtr SwapchainTexture { get; private set; }
    public uint Width { get; private set; }
    public uint Height { get; private set; }
    public SDL.GPUTextureFormat SwapchainFormat => SDL.GetGPUSwapchainTextureFormat(device, window);
    public string Driver => SDL.GetGPUDeviceDriver(device);

    public SdlGraphicsDevice(Control control, bool debug = false, GraphicsBackend backend = GraphicsBackend.Automatic)
    {
        this.control = control ?? throw new ArgumentNullException(nameof(control));
        string driver = backend switch
        {
            GraphicsBackend.Automatic => null,
            GraphicsBackend.Direct3D12 => "direct3d12",
            GraphicsBackend.Vulkan => "vulkan",
            _ => throw new GraphicsBackendException($"Unknown graphics backend: {backend}.")
        };
        if (driver != null && !SDL.SetHintWithPriority("SDL_GPU_DRIVER", driver, SDL.HintPriority.Override))
            throw new GraphicsBackendException($"Unable to select the {backend} graphics backend: {SDL.GetError()}");
        if (!SDL.InitSubSystem(SDL.InitFlags.Video))
            throw Error("initialize video");
        videoInitialized = true;
        try
        {
            // WinForms owns drag-and-drop for the wrapped panel and its parent.
            SDL.SetEventEnabled((uint)SDL.EventType.DropFile, false);
            SDL.SetEventEnabled((uint)SDL.EventType.DropText, false);
            shaderCompiler = new SdlShaderCompiler();
            var formats = ShaderCross.GetSPIRVShaderFormats();
            device = SDL.CreateGPUDevice(formats, debug, driver);
            if (device == IntPtr.Zero)
                throw new GraphicsBackendException($"Unable to create the {backend} graphics device: {SDL.GetError()}");
            if (driver != null && !string.Equals(Driver, driver, StringComparison.OrdinalIgnoreCase))
                throw new GraphicsBackendException($"The requested {backend} graphics backend is unavailable; SDL selected {Driver}.");
            AttachWindow();
            control.HandleCreated += OnHandleCreated;
            control.HandleDestroyed += OnHandleDestroyed;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void AttachWindow()
    {
        CheckThread();
        if (window != IntPtr.Zero)
            throw new InvalidOperationException("The SDL window is already attached.");
        uint properties = SDL.CreateProperties();
        if (properties == 0)
            throw Error("create window properties");
        try
        {
            if (!SDL.SetPointerProperty(properties, "SDL.window.create.win32.hwnd", control.Handle))
                throw Error("set the WinForms window handle");
            window = SDL.CreateWindowWithProperties(properties);
            if (window == IntPtr.Zero)
                throw Error("wrap the WinForms panel");
        }
        finally
        {
            SDL.DestroyProperties(properties);
        }
        try
        {
            if (!SDL.ClaimWindowForGPUDevice(device, window))
                throw Error("claim the WinForms panel");
            windowClaimed = true;
            if (!vsync)
                ApplyPresentMode(false);
        }
        catch
        {
            DetachWindow();
            throw;
        }
    }

    private void DetachWindow()
    {
        if (window == IntPtr.Zero)
            return;
        if (commandBuffer != IntPtr.Zero)
            throw new InvalidOperationException("The render window cannot be recreated during an active GPU frame.");
        if (windowClaimed)
        {
            SDL.ReleaseWindowFromGPUDevice(device, window);
            windowClaimed = false;
        }
        SDL.DestroyWindow(window);
        window = IntPtr.Zero;
    }

    private void OnHandleCreated(object sender, EventArgs e) => AttachWindow();
    private void OnHandleDestroyed(object sender, EventArgs e) => DetachWindow();

    public SdlShader CreateShader(string name, string source, bool borderU = false, bool borderV = false)
    {
        CheckThread();
        var shader = shaderCompiler.CreateShader(this, name, source, borderU, borderV);
        shaders.Add(shader);
        return shader;
    }

    internal void UnregisterShader(SdlShader shader) => shaders.Remove(shader);

    public SdlPipeline CreatePipeline(in SDL.GPUGraphicsPipelineCreateInfo info,
        ReadOnlySpan<SDL.GPUVertexBufferDescription> buffers, ReadOnlySpan<SDL.GPUVertexAttribute> attributes,
        ReadOnlySpan<SDL.GPUColorTargetDescription> targets)
    {
        CheckThread();
        var pipeline = new SdlPipeline(this, in info, buffers, attributes, targets);
        pipelines.Add(pipeline);
        return pipeline;
    }

    internal void UnregisterPipeline(SdlPipeline pipeline) => pipelines.Remove(pipeline);

    public SdlSampler CreateSampler(in SDL.GPUSamplerCreateInfo info)
    {
        CheckThread();
        var sampler = new SdlSampler(this, in info);
        samplers.Add(sampler);
        return sampler;
    }

    internal void UnregisterSampler(SdlSampler sampler) => samplers.Remove(sampler);

    public SdlBuffer CreateBuffer<T>(ReadOnlySpan<T> data, SDL.GPUBufferUsageFlags usage) where T : unmanaged
    {
        CheckThread();
        return SdlBuffer.Create(this, data, usage);
    }

    internal void RegisterBuffer(SdlBuffer buffer) => buffers.Add(buffer);
    internal void UnregisterBuffer(SdlBuffer buffer) => buffers.Remove(buffer);

    public SdlTexture CreateTexture(int width, int height, byte[][] mipmaps)
    {
        CheckThread();
        return SdlTexture.Create(this, width, height, mipmaps);
    }

    public SdlTexture CreateTarget(int width, int height, SDL.GPUTextureFormat format,
        SDL.GPUTextureUsageFlags usage)
    {
        CheckThread();
        return SdlTexture.CreateTarget(this, width, height, format, usage);
    }

    public SdlTexture CreateTextureWithGeneratedMipmaps(int width, int height, byte[] pixels)
    {
        CheckThread();
        return SdlTexture.CreateWithGeneratedMipmaps(this, width, height, pixels);
    }

    internal void RegisterTexture(SdlTexture texture) => textures.Add(texture);
    internal void UnregisterTexture(SdlTexture texture) => textures.Remove(texture);

    public bool VSync
    {
        get => vsync;
        set
        {
            CheckThread();
            if (value == vsync)
                return;
            if (window != IntPtr.Zero)
                ApplyPresentMode(value);
            vsync = value;
        }
    }

    private void ApplyPresentMode(bool enabled)
    {
        var mode = enabled ? SDL.GPUPresentMode.VSync : SDL.GPUPresentMode.Immediate;
        if (!SDL.WindowSupportsGPUPresentMode(device, window, mode))
            throw new NotSupportedException($"SDL GPU driver '{Driver}' does not support {mode} presentation.");
        if (!SDL.SetGPUSwapchainParameters(device, window, SDL.GPUSwapchainComposition.SDR, mode))
            throw Error("change presentation mode");
    }

    public bool BeginFrame()
    {
        CheckThread();
        if (commandBuffer != IntPtr.Zero)
            throw new InvalidOperationException("An SDL GPU frame is already active.");
        if (control.IsDisposed || window == IntPtr.Zero || control.ClientSize.Width <= 0 || control.ClientSize.Height <= 0)
            return false;

        commandBuffer = SDL.AcquireGPUCommandBuffer(device);
        if (commandBuffer == IntPtr.Zero)
            throw Error("acquire command buffer");
        if (!SDL.WaitAndAcquireGPUSwapchainTexture(commandBuffer, window, out var texture, out uint width, out uint height))
        {
            string error = SDL.GetError();
            SDL.CancelGPUCommandBuffer(commandBuffer);
            commandBuffer = IntPtr.Zero;
            throw new InvalidOperationException($"Unable to acquire swapchain texture: {error}");
        }
        SwapchainTexture = texture;
        Width = width;
        Height = height;
        if (texture != IntPtr.Zero)
            return true;

        Present();
        return false;
    }

    public IntPtr BeginColorPass(SDL.FColor color, SDL.GPULoadOp loadOp)
    {
        var target = new SDL.GPUColorTargetInfo
        {
            Texture = SwapchainTexture,
            ClearColor = color,
            LoadOp = loadOp,
            StoreOp = SDL.GPUStoreOp.Store
        };
        return BeginPass(target, null);
    }

    public IntPtr BeginPass(SDL.GPUColorTargetInfo color, SDL.GPUDepthStencilTargetInfo? depth)
    {
        CheckThread();
        if (commandBuffer == IntPtr.Zero || SwapchainTexture == IntPtr.Zero || renderPass != IntPtr.Zero)
            throw new InvalidOperationException("A swapchain texture must be acquired before beginning a render pass.");
        if (color.Texture == IntPtr.Zero)
            throw new ArgumentException("A render target is required.", nameof(color));
        ReadOnlySpan<SDL.GPUColorTargetInfo> colors = stackalloc[] { color };
        if (depth.HasValue)
        {
            var depthTarget = depth.Value;
            renderPass = SDL.BeginGPURenderPass(commandBuffer, colors, 1, in depthTarget);
        }
        else
            renderPass = SDL.BeginGPURenderPass(commandBuffer, colors, 1, IntPtr.Zero);
        if (renderPass == IntPtr.Zero)
            throw Error("begin render pass");
        return renderPass;
    }

    public void EndPass()
    {
        CheckThread();
        if (renderPass == IntPtr.Zero)
            throw new InvalidOperationException("No SDL GPU render pass is active.");
        SDL.EndGPURenderPass(renderPass);
        renderPass = IntPtr.Zero;
    }

    public void Present()
    {
        CheckThread();
        if (commandBuffer == IntPtr.Zero)
            throw new InvalidOperationException("No SDL GPU frame is active.");
        if (renderPass != IntPtr.Zero)
            EndPass();
        IntPtr submitted = commandBuffer;
        commandBuffer = IntPtr.Zero;
        SwapchainTexture = IntPtr.Zero;
        if (!SDL.SubmitGPUCommandBuffer(submitted))
            throw Error("submit command buffer");
    }

    public void Dispose()
    {
        if (disposed)
            return;
        if (Environment.CurrentManagedThreadId != ownerThread)
            throw new InvalidOperationException("The SDL GPU device must be disposed on its owning thread.");
        control.HandleCreated -= OnHandleCreated;
        control.HandleDestroyed -= OnHandleDestroyed;
        if (commandBuffer != IntPtr.Zero)
            Present();
        foreach (var buffer in new List<SdlBuffer>(buffers))
            buffer.Dispose();
        foreach (var texture in new List<SdlTexture>(textures))
            texture.Dispose();
        foreach (var sampler in new List<SdlSampler>(samplers))
            sampler.Dispose();
        foreach (var pipeline in new List<SdlPipeline>(pipelines))
            pipeline.Dispose();
        foreach (var shader in new List<SdlShader>(shaders))
            shader.Dispose();
        DetachWindow();
        disposed = true;
        if (device != IntPtr.Zero)
        {
            SDL.DestroyGPUDevice(device);
            device = IntPtr.Zero;
        }
        shaderCompiler?.Dispose();
        if (videoInitialized)
        {
            SDL.QuitSubSystem(SDL.InitFlags.Video);
            videoInitialized = false;
        }
    }

    internal void CheckThread()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Environment.CurrentManagedThreadId != ownerThread)
            throw new InvalidOperationException("The SDL GPU device must be used on its owning thread.");
    }

    private static InvalidOperationException Error(string operation) =>
        new($"Unable to {operation}: {SDL.GetError()}");
}
