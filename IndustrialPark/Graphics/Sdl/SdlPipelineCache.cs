using System;
using System.Collections.Generic;
using SDL3;

namespace IndustrialPark.Sdl;

internal enum SdlVertexLayout
{
    None,
    Position3,
    Position3ColorUv,
    Position4ColorUv,
    Position4ColorUvNormal
}

internal readonly record struct SdlBlendSettings(
    bool Enabled, SDL.GPUBlendOp ColorOperation, SDL.GPUBlendFactor SourceColor,
    SDL.GPUBlendFactor DestinationColor, SDL.GPUBlendOp AlphaOperation,
    SDL.GPUBlendFactor SourceAlpha, SDL.GPUBlendFactor DestinationAlpha)
{
    public static SdlBlendSettings Opaque => new(false, SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.One,
        SDL.GPUBlendFactor.Zero, SDL.GPUBlendOp.Add, SDL.GPUBlendFactor.One, SDL.GPUBlendFactor.Zero);

    public SdlBlendSettings ForSelectionMask()
    {
        var source = Enabled ? SourceColor : SDL.GPUBlendFactor.One;
        var color = source == SDL.GPUBlendFactor.Zero ? SDL.GPUBlendFactor.Zero
            : source == SDL.GPUBlendFactor.SrcAlpha || source == SDL.GPUBlendFactor.SrcAlphaSaturate
                ? SDL.GPUBlendFactor.SrcAlpha : SDL.GPUBlendFactor.One;
        return new SdlBlendSettings(true, SDL.GPUBlendOp.Add, color, SDL.GPUBlendFactor.One,
            SDL.GPUBlendOp.Add, source == SDL.GPUBlendFactor.Zero ? SDL.GPUBlendFactor.Zero : SDL.GPUBlendFactor.One,
            SDL.GPUBlendFactor.One);
    }
}

internal readonly record struct SdlPipelineKey(
    SdlShader Shader, SdlVertexLayout VertexLayout, SDL.GPUPrimitiveType Primitive,
    SDL.GPUCullMode Cull, SDL.GPUFillMode Fill, SDL.GPUTextureFormat ColorFormat,
    SDL.GPUTextureFormat? DepthFormat, bool DepthTest, bool DepthWrite, SdlBlendSettings Blend,
    bool DepthClip = true, uint VertexStride = 0);

internal sealed class SdlPipelineCache : IDisposable
{
    private readonly SdlGraphicsDevice device;
    private readonly Dictionary<SdlPipelineKey, SdlPipeline> pipelines = new();
    private SdlPipelineKey lastKey;
    private SdlPipeline lastPipeline;
    private bool disposed;

    public SdlPipelineCache(SdlGraphicsDevice device) => this.device = device;

    public SdlPipeline Get(SdlPipelineKey key)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        device.CheckThread();
        if (key.Shader.VertexShader == IntPtr.Zero || key.Shader.FragmentShader == IntPtr.Zero)
            throw new ObjectDisposedException(nameof(key.Shader));
        if (lastPipeline != null && key.Equals(lastKey))
            return lastPipeline;
        if (pipelines.TryGetValue(key, out var existing))
        {
            lastKey = key;
            lastPipeline = existing;
            return existing;
        }

        var (stride, attributes) = VertexInput(key.VertexLayout);
        if (key.VertexStride != 0)
            stride = key.VertexStride;
        SDL.GPUVertexBufferDescription[] buffers = stride == 0 ? [] :
            [new() { Slot = 0, Pitch = stride, InputRate = SDL.GPUVertexInputRate.Vertex }];
        var info = new SDL.GPUGraphicsPipelineCreateInfo
        {
            VertexShader = key.Shader.VertexShader,
            FragmentShader = key.Shader.FragmentShader,
            PrimitiveType = key.Primitive,
            RasterizerState = new SDL.GPURasterizerState
            {
                CullMode = key.Cull, FillMode = key.Fill, FrontFace = SDL.GPUFrontFace.CounterClockwise,
                EnableDepthClip = key.DepthClip
            },
            MultisampleState = new SDL.GPUMultisampleState { SampleCount = SDL.GPUSampleCount.SampleCount1 },
            DepthStencilState = new SDL.GPUDepthStencilState
            {
                CompareOp = SDL.GPUCompareOp.Less,
                EnableDepthTest = key.DepthTest && key.DepthFormat.HasValue,
                EnableDepthWrite = key.DepthWrite && key.DepthFormat.HasValue
            },
            TargetInfo = new SDL.GPUGraphicsPipelineTargetInfo
            {
                HasDepthStencilTarget = key.DepthFormat.HasValue,
                DepthStencilFormat = key.DepthFormat.GetValueOrDefault()
            }
        };
        var blend = key.Blend;
        SDL.GPUColorTargetDescription[] targets =
        [
            new()
            {
                Format = key.ColorFormat,
                BlendState = new SDL.GPUColorTargetBlendState
                {
                    EnableBlend = blend.Enabled,
                    ColorBlendOp = blend.ColorOperation,
                    SrcColorBlendFactor = blend.SourceColor,
                    DstColorBlendFactor = blend.DestinationColor,
                    AlphaBlendOp = blend.AlphaOperation,
                    SrcAlphaBlendFactor = blend.SourceAlpha,
                    DstAlphaBlendFactor = blend.DestinationAlpha
                }
            }
        ];
        var pipeline = device.CreatePipeline(in info, buffers, attributes, targets);
        pipelines.Add(key, pipeline);
        lastKey = key;
        lastPipeline = pipeline;
        return pipeline;
    }

    private static (uint, SDL.GPUVertexAttribute[]) VertexInput(SdlVertexLayout layout) => layout switch
    {
        SdlVertexLayout.None => (0, []),
        SdlVertexLayout.Position3 => (12, [new() { Location = 0, Format = SDL.GPUVertexElementFormat.Float3 }]),
        SdlVertexLayout.Position3ColorUv => (24,
        [
            new() { Location = 0, Format = SDL.GPUVertexElementFormat.Float3 },
            new() { Location = 1, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 12 },
            new() { Location = 2, Format = SDL.GPUVertexElementFormat.Float2, Offset = 16 }
        ]),
        SdlVertexLayout.Position4ColorUv => (28,
        [
            new() { Location = 0, Format = SDL.GPUVertexElementFormat.Float4 },
            new() { Location = 1, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 16 },
            new() { Location = 2, Format = SDL.GPUVertexElementFormat.Float2, Offset = 20 }
        ]),
        SdlVertexLayout.Position4ColorUvNormal => (40,
        [
            new() { Location = 0, Format = SDL.GPUVertexElementFormat.Float4 },
            new() { Location = 1, Format = SDL.GPUVertexElementFormat.Ubyte4Norm, Offset = 16 },
            new() { Location = 2, Format = SDL.GPUVertexElementFormat.Float2, Offset = 20 },
            new() { Location = 3, Format = SDL.GPUVertexElementFormat.Float3, Offset = 28 }
        ]),
        _ => throw new ArgumentOutOfRangeException(nameof(layout))
    };

    public void Dispose()
    {
        if (disposed)
            return;
        foreach (var pipeline in pipelines.Values)
            pipeline.Dispose();
        pipelines.Clear();
        lastPipeline = null;
        disposed = true;
    }
}
