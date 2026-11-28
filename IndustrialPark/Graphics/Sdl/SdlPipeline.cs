using System;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class SdlPipeline : IDisposable
{
    private readonly SdlGraphicsDevice owner;
    private IntPtr pipeline;

    public IntPtr Handle => pipeline != IntPtr.Zero
        ? pipeline
        : throw new ObjectDisposedException(nameof(SdlPipeline));

    internal SdlPipeline(SdlGraphicsDevice owner, in SDL.GPUGraphicsPipelineCreateInfo info,
        ReadOnlySpan<SDL.GPUVertexBufferDescription> buffers, ReadOnlySpan<SDL.GPUVertexAttribute> attributes,
        ReadOnlySpan<SDL.GPUColorTargetDescription> targets)
    {
        this.owner = owner;
        pipeline = SDL.CreateGPUGraphicsPipeline(owner.Device, in info, buffers, attributes, targets);
        if (pipeline == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to create SDL graphics pipeline: {SDL.GetError()}");
    }

    public void Dispose()
    {
        if (pipeline == IntPtr.Zero)
            return;
        owner.CheckThread();
        SDL.ReleaseGPUGraphicsPipeline(owner.Device, pipeline);
        pipeline = IntPtr.Zero;
        owner.UnregisterPipeline(this);
    }
}
