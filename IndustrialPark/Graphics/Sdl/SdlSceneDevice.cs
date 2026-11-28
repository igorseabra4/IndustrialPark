using System;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class SdlSceneDevice : IDisposable
{
    private readonly SdlGraphicsDevice graphics;
    private readonly SdlPipelineCache pipelines;
    private SdlTexture depth;
    private SdlTexture mask;
    private SDL.GPUTextureFormat depthFormat;
    private bool maskPass;
    private bool depthClip;
    private bool disposed;
    private SdlPipeline boundPipeline;
    private SdlBuffer boundVertices;
    private SdlBuffer boundIndices;
    private SdlTexture boundTexture;
    private SdlSampler boundSampler;
    private SdlTexture boundStorageTexture;

    public SdlTexture SelectionMask => mask;

    public SdlSceneDevice(SdlGraphicsDevice graphics)
    {
        this.graphics = graphics;
        pipelines = new SdlPipelineCache(graphics);
    }

    public bool BeginFrame(SDL.FColor clearColor, bool highQuality)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!graphics.BeginFrame())
            return false;
        try
        {
            EnsureTargets(highQuality);
            depthClip = highQuality;
            BeginMainPass(SDL.GPULoadOp.Clear, clearColor);
            return true;
        }
        catch
        {
            graphics.Present();
            throw;
        }
    }

    private void EnsureTargets(bool highQuality)
    {
        var format = highQuality && SDL.GPUTextureSupportsFormat(graphics.Device,
            SDL.GPUTextureFormat.D32Float, SDL.GPUTextureType.TextureType2D,
            SDL.GPUTextureUsageFlags.DepthStencilTarget)
            ? SDL.GPUTextureFormat.D32Float : highQuality ? SDL.GPUTextureFormat.D24Unorm : SDL.GPUTextureFormat.D16Unorm;
        if (depth != null && mask != null && depth.Width == graphics.Width && depth.Height == graphics.Height && depthFormat == format)
            return;

        SdlTexture newDepth = graphics.CreateTarget((int)graphics.Width, (int)graphics.Height, format,
            SDL.GPUTextureUsageFlags.DepthStencilTarget);
        SdlTexture newMask;
        try
        {
            newMask = graphics.CreateTarget((int)graphics.Width, (int)graphics.Height,
                SDL.GPUTextureFormat.R8G8B8A8Unorm,
                SDL.GPUTextureUsageFlags.ColorTarget | SDL.GPUTextureUsageFlags.GraphicsStorageRead);
        }
        catch
        {
            newDepth.Dispose();
            throw;
        }
        depth?.Dispose();
        mask?.Dispose();
        depth = newDepth;
        mask = newMask;
        depthFormat = format;
    }

    private void BeginMainPass(SDL.GPULoadOp load, SDL.FColor clearColor)
    {
        var color = new SDL.GPUColorTargetInfo
        {
            Texture = graphics.SwapchainTexture, LoadOp = load, StoreOp = SDL.GPUStoreOp.Store,
            ClearColor = clearColor
        };
        var depthTarget = new SDL.GPUDepthStencilTargetInfo
        {
            Texture = depth.Handle, ClearDepth = 1, LoadOp = load, StoreOp = SDL.GPUStoreOp.Store,
            StencilLoadOp = SDL.GPULoadOp.DontCare, StencilStoreOp = SDL.GPUStoreOp.DontCare
        };
        graphics.BeginPass(color, depthTarget);
        ResetBindings();
        maskPass = false;
    }

    public void BeginSelectionMask()
    {
        if (maskPass || graphics.RenderPass == IntPtr.Zero)
            throw new InvalidOperationException("The main render pass must be active before drawing a selection mask.");
        graphics.EndPass();
        var color = new SDL.GPUColorTargetInfo
        {
            Texture = mask.Handle, LoadOp = SDL.GPULoadOp.Clear, StoreOp = SDL.GPUStoreOp.Store
        };
        graphics.BeginPass(color, null);
        ResetBindings();
        maskPass = true;
    }

    public void EndSelectionMask()
    {
        if (!maskPass)
            throw new InvalidOperationException("The selection mask pass is not active.");
        graphics.EndPass();
        BeginMainPass(SDL.GPULoadOp.Load, default);
    }

    public void Draw(SdlShader shader, SdlVertexLayout layout, SDL.GPUPrimitiveType primitive,
        SDL.GPUCullMode cull, SDL.GPUFillMode fill, SdlBlendSettings blend, bool depthTest, bool depthWrite,
        SdlBuffer vertices, SdlBuffer indices, uint count, uint first,
        ReadOnlySpan<byte> uniformData, SdlTexture texture = null, SdlSampler sampler = null,
        SdlTexture storageTexture = null, uint vertexStride = 0)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        graphics.CheckThread();
        if (graphics.RenderPass == IntPtr.Zero)
            throw new InvalidOperationException("A render pass must be active before drawing.");
        if (layout != SdlVertexLayout.None && vertices == null)
            throw new ArgumentNullException(nameof(vertices));
        if (shader.FragmentResources.NumSamplers != 0 && (texture == null || sampler == null))
            throw new ArgumentException("The shader requires a texture and sampler.");
        if (shader.UsesBorderSampling && sampler != null &&
            (sampler.Anisotropic || !sampler.LinearFiltering ||
             (shader.BorderU && sampler.AddressU != SDL.GPUSamplerAddressMode.ClampToEdge) ||
             (shader.BorderV && sampler.AddressV != SDL.GPUSamplerAddressMode.ClampToEdge)))
            throw new NotSupportedException("SDL border emulation requires linear filtering and clamp-to-edge on border axes.");
        if (shader.FragmentResources.NumStorageTextures != 0 && storageTexture == null)
            throw new ArgumentNullException(nameof(storageTexture));
        if ((shader.VertexResources.NumUniformBuffers != 0 || shader.FragmentResources.NumUniformBuffers != 0) && uniformData.IsEmpty)
            throw new ArgumentException("The shader requires uniform data.", nameof(uniformData));

        var key = new SdlPipelineKey(shader, layout, primitive, cull, fill,
            maskPass ? SDL.GPUTextureFormat.R8G8B8A8Unorm : graphics.SwapchainFormat,
            maskPass ? null : depthFormat, depthTest, depthWrite, maskPass ? blend.ForSelectionMask() : blend,
            depthClip, vertexStride);
        var pipeline = pipelines.Get(key);
        IntPtr pass = graphics.RenderPass;
        if (shader.VertexResources.NumUniformBuffers != 0)
            SDL.PushGPUVertexUniformData(graphics.CommandBuffer, 0, uniformData, (uint)uniformData.Length);
        if (shader.FragmentResources.NumUniformBuffers != 0)
            SDL.PushGPUFragmentUniformData(graphics.CommandBuffer, 0, uniformData, (uint)uniformData.Length);
        IntPtr pipelineHandle = pipeline.Handle;
        if (boundPipeline != pipeline)
        {
            ResetBindings();
            SDL.BindGPUGraphicsPipeline(pass, pipelineHandle);
            boundPipeline = pipeline;
        }
        if (vertices != null)
        {
            IntPtr handle = vertices.Handle;
            if (boundVertices != vertices)
            {
                ReadOnlySpan<SDL.GPUBufferBinding> bindings = stackalloc[] { new SDL.GPUBufferBinding { Buffer = handle } };
                SDL.BindGPUVertexBuffers(pass, 0, bindings, 1);
                boundVertices = vertices;
            }
        }
        if (texture != null && sampler != null && shader.FragmentResources.NumSamplers != 0)
        {
            IntPtr textureHandle = texture.Handle;
            IntPtr samplerHandle = sampler.Handle;
            if (boundTexture != texture || boundSampler != sampler)
            {
                ReadOnlySpan<SDL.GPUTextureSamplerBinding> bindings = stackalloc[]
                {
                    new SDL.GPUTextureSamplerBinding { Texture = textureHandle, Sampler = samplerHandle }
                };
                SDL.BindGPUFragmentSamplers(pass, 0, bindings, 1);
                boundTexture = texture;
                boundSampler = sampler;
            }
        }
        if (storageTexture != null && shader.FragmentResources.NumStorageTextures != 0)
        {
            IntPtr handle = storageTexture.Handle;
            if (boundStorageTexture != storageTexture)
            {
                ReadOnlySpan<IntPtr> bindings = stackalloc[] { handle };
                SDL.BindGPUFragmentStorageTextures(pass, 0, bindings, 1);
                boundStorageTexture = storageTexture;
            }
        }
        if (indices != null)
        {
            IntPtr handle = indices.Handle;
            if (boundIndices != indices)
            {
                var binding = new SDL.GPUBufferBinding { Buffer = handle };
                SDL.BindGPUIndexBuffer(pass, in binding, SDL.GPUIndexElementSize.IndexElementSize32Bit);
                boundIndices = indices;
            }
            SDL.DrawGPUIndexedPrimitives(pass, count, 1, first, 0, 0);
        }
        else
            SDL.DrawGPUPrimitives(pass, count, 1, first, 0);
    }

    private void ResetBindings()
    {
        boundPipeline = null;
        boundVertices = null;
        boundIndices = null;
        boundTexture = null;
        boundSampler = null;
        boundStorageTexture = null;
    }

    public void Present() => graphics.Present();

    public void Dispose()
    {
        if (disposed)
            return;
        if (graphics.CommandBuffer != IntPtr.Zero)
            graphics.Present();
        pipelines.Dispose();
        depth?.Dispose();
        mask?.Dispose();
        disposed = true;
    }
}
