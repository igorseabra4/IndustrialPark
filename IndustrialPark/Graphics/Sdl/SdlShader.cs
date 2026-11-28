using System;
using System.Runtime.InteropServices;
using SDL3;

namespace IndustrialPark.Sdl;

internal sealed class SdlShaderCompiler : IDisposable
{
    private bool disposed;

    public SdlShaderCompiler()
    {
        if (!ShaderCross.Init())
            throw new InvalidOperationException($"Unable to initialize SDL shader compiler: {SDL.GetError()}");
    }

    public SdlShader CreateShader(SdlGraphicsDevice device, string name, string source, bool borderU, bool borderV)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return new SdlShader(device, name, source, borderU, borderV);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        ShaderCross.Quit();
    }
}

internal sealed class SdlShader : IDisposable
{
    private readonly SdlGraphicsDevice owner;
    private IntPtr vertexShader;
    private IntPtr fragmentShader;

    public IntPtr VertexShader => vertexShader;
    public IntPtr FragmentShader => fragmentShader;
    public ShaderCross.GraphicsShaderResourceInfo VertexResources { get; private set; }
    public ShaderCross.GraphicsShaderResourceInfo FragmentResources { get; private set; }
    public bool BorderU { get; }
    public bool BorderV { get; }
    public bool UsesBorderSampling => BorderU || BorderV;

    internal SdlShader(SdlGraphicsDevice owner, string name, string source, bool borderU, bool borderV)
    {
        ArgumentNullException.ThrowIfNull(source);
        this.owner = owner;
        BorderU = borderU;
        BorderV = borderV;
        try
        {
            vertexShader = Compile(owner.Device, name, source, "VS", ShaderCross.ShaderStage.Vertex, false, false, out var vertexResources);
            VertexResources = vertexResources;
            fragmentShader = Compile(owner.Device, name, source, "PS", ShaderCross.ShaderStage.Fragment, borderU, borderV, out var fragmentResources);
            FragmentResources = fragmentResources;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static IntPtr Compile(IntPtr device, string name, string source, string entryPoint,
        ShaderCross.ShaderStage stage, bool borderU, bool borderV, out ShaderCross.GraphicsShaderResourceInfo resources)
    {
        string uniformRegister = stage == ShaderCross.ShaderStage.Vertex
            ? "register(b0, space1)" : "register(b0, space3)";
        string shaderSource = "#define SDL_GPU 1\n" + source.Replace("register(b0)", uniformRegister)
            .Replace("Texture2D textureMap;", "Texture2D textureMap : register(t0, space2);")
            .Replace("SamplerState textureSampler;", "SamplerState textureSampler : register(s0, space2);")
            .Replace("register(t0)", "register(t0, space2)");
        if (borderU || borderV)
        {
            const string sample = "textureMap.Sample(textureSampler, input.texcoord)";
            const string samplerDeclaration = "SamplerState textureSampler : register(s0, space2);";
            if (!shaderSource.Contains(sample) || !shaderSource.Contains(samplerDeclaration))
                throw new InvalidOperationException($"Shader {name} does not support border sampling.");
            shaderSource = shaderSource.Replace(samplerDeclaration, samplerDeclaration + BorderSampling)
                .Replace(sample, "SDLBorderSample(input.texcoord.xy)")
                .Insert(0, (borderU ? "#define SDL_BORDER_U 1\n" : "") + (borderV ? "#define SDL_BORDER_V 1\n" : ""));
        }

        IntPtr code = ShaderCross.CompileSPIRVFromHLSL(shaderSource, entryPoint, stage, out var size, null, 0);
        if (code == IntPtr.Zero)
            throw new InvalidOperationException($"Unable to compile {name} {entryPoint}: {SDL.GetError()}");
        try
        {
            IntPtr reflection = ShaderCross.ReflectGraphicsSPIRV(code, size, 0);
            if (reflection == IntPtr.Zero)
                throw new InvalidOperationException($"Unable to reflect {name} {entryPoint}: {SDL.GetError()}");
            try
            {
                resources = Marshal.PtrToStructure<ShaderCross.GraphicsShaderMetadata>(reflection).ResourceInfo;
                IntPtr shader = ShaderCross.CompileGraphicsShaderFromSPIRV(device, code, size, entryPoint, stage, in resources, 0, 0);
                if (shader == IntPtr.Zero)
                    throw new InvalidOperationException($"Unable to create {name} {entryPoint} GPU shader: {SDL.GetError()}");
                return shader;
            }
            finally
            {
                SDL.Free(reflection);
            }
        }
        finally
        {
            SDL.Free(code);
        }
    }

    private const string BorderSampling = """

float4 SDLBorderSampleLevel(float2 uv, uint level)
{
    uint width, height, levels;
    textureMap.GetDimensions(level, width, height, levels);
    float coverage = 1.0;
#ifdef SDL_BORDER_U
    coverage *= saturate(min(uv.x * width + 0.5, (1.0 - uv.x) * width + 0.5));
#endif
#ifdef SDL_BORDER_V
    coverage *= saturate(min(uv.y * height + 0.5, (1.0 - uv.y) * height + 0.5));
#endif
    return lerp(float4(0, 0, 0, 1), textureMap.SampleLevel(textureSampler, uv, level), coverage);
}

float4 SDLBorderSample(float2 uv)
{
    uint width, height, levels;
    textureMap.GetDimensions(0, width, height, levels);
    float lod = clamp(textureMap.CalculateLevelOfDetail(textureSampler, uv), 0.0, float(levels - 1));
    uint lower = (uint)floor(lod);
    uint upper = min(lower + 1, levels - 1);
    return lerp(SDLBorderSampleLevel(uv, lower), SDLBorderSampleLevel(uv, upper), frac(lod));
}
""";

    public void Dispose()
    {
        if (vertexShader == IntPtr.Zero && fragmentShader == IntPtr.Zero)
            return;
        owner.CheckThread();
        if (vertexShader != IntPtr.Zero)
        {
            SDL.ReleaseGPUShader(owner.Device, vertexShader);
            vertexShader = IntPtr.Zero;
        }
        if (fragmentShader != IntPtr.Zero)
        {
            SDL.ReleaseGPUShader(owner.Device, fragmentShader);
            fragmentShader = IntPtr.Zero;
        }
        owner.UnregisterShader(this);
    }
}
