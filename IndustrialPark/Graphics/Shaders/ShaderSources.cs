namespace IndustrialPark;

internal static class ShaderSources
{
    internal const string Basic = """
cbuffer data :register(b0)
{
	float4x4 worldViewProj;
	float4 color;
};

struct VS_IN
{
	float4 position : POSITION;
};

struct PS_IN
{
	float4 position : SV_POSITION;
	float4 color: COLOR;
#ifdef SDL_GPU
	[[vk::builtin("PointSize")]] float pointSize : PSIZE;
#endif
};

PS_IN VS(VS_IN input)
{
	PS_IN output = (PS_IN)0;
	
	output.position = mul(worldViewProj, input.position);
	output.color = color;
#ifdef SDL_GPU
	output.pointSize = 1.0f;
#endif

	return output;
}

float4 PS(PS_IN input) : SV_Target
{
	return input.color;
}
""";

    internal const string Tinted = """
cbuffer data :register(b0)
{
	float4x4 worldViewProj;
	float4 color;
	float4 uvAnim;
};

struct VS_IN
{
	float4 position : POSITION;
	float4 color : COLOR;
	float4 texcoord : TEXCOORD;
};

struct PS_IN
{
	float4 position : SV_POSITION;
	float4 color : COLOR;
	float4 texcoord : TEXCOORD;
};

Texture2D textureMap;
SamplerState textureSampler;

PS_IN VS(VS_IN input)
{
	PS_IN output = (PS_IN)0;

	output.position = mul(worldViewProj, input.position);
	output.texcoord = input.texcoord + uvAnim;
	output.color = input.color * color;

	return output;
}

float4 PS(PS_IN input) : SV_Target
{
	return textureMap.Sample(textureSampler, input.texcoord) * input.color;
}
""";

    internal const string FogLight = """
#define MAX_DIRECTIONAL_LIGHTS 8

struct DirectionalLight
{
    float4 Direction;
    float4 Color;
};

cbuffer data :register(b0)
{
	float4x4 WorldViewProj;
    float4x4 World;
	float4 Color;
    float4 MaterialColor;
	float4 UVAnim;
    float4 FogColor;
    float FogStart;
    float FogEnd;
    bool FogEnable;
    bool VertexColorEnable;
    DirectionalLight Lights[8];
    float4 AmbientColor;
    bool LightingEnable;
    float DiffuseMult;
    float AmbientMult;
    float4 SelectedColor;
    float AlphaDiscard;
};


struct VS_IN
{
	float4 position : POSITION;
	float4 color : COLOR;
	float4 texcoord : TEXCOORD;
    float3 normal : NORMAL;
};

struct PS_IN
{
	float4 position : SV_POSITION;
	float4 color : COLOR;
	float4 texcoord : TEXCOORD;
    float fogfactor : FOG;
};

Texture2D textureMap;
SamplerState textureSampler;

PS_IN VS(VS_IN input)
{
	PS_IN output = (PS_IN)0;
	
    output.position = mul(WorldViewProj, input.position);
	output.texcoord = input.texcoord + UVAnim;
    // Avoid an unused varying that breaks cross-compiled shader linkage.
    float3 normal = normalize(mul((float3x3)World, input.normal));
    output.fogfactor = saturate((FogEnd - output.position.z) / (FogEnd - FogStart));
    
    float4 finalColor;
    if (dot(SelectedColor, SelectedColor) == 0)
    {
        finalColor = VertexColorEnable ? input.color : (LightingEnable ? float4(0, 0, 0, 1) : float4(1, 1, 1, 1));
        
        if (LightingEnable)
        {
            finalColor.rgb += AmbientColor.rgb * AmbientMult;
        
            float3 lightColor = float3(0, 0, 0);
            for (int i = 0; i < MAX_DIRECTIONAL_LIGHTS; i++)
            {
                DirectionalLight light = Lights[i];
                lightColor += max(dot(normal, normalize(light.Direction.xyz)), 0.0) * light.Color.rgb;
            }
            lightColor = min(lightColor, float3(1, 1, 1));
            finalColor.rgb += lightColor * DiffuseMult;
        }
    
        finalColor *= MaterialColor;
    }
    else
    {
        finalColor = SelectedColor;
        finalColor.a = 1.0;
    }
    
    output.color = finalColor;

	return output;
}

float4 PS(PS_IN input) : SV_Target
{
    float4 finalColor = input.color;
    finalColor *= textureMap.Sample(textureSampler, input.texcoord);
	
    // TODO
	// Only testing the alpha channel causes certain tikis in movie to disappear
	// We discard fully transparent pixels with no RGB values
    if (dot(finalColor, finalColor) == 0)
        discard;
    //if (!(finalColor.a > AlphaDiscard))
    //    discard;

    if (FogEnable)
        finalColor.rgb = input.fogfactor * finalColor.rgb + (1.0 - input.fogfactor) * FogColor.rgb;
	
    return finalColor;
}
""";

    internal const string JSP = """
cbuffer data : register(b0)
{
    float4x4 WorldViewProj;
    float4 MaterialColor;
    float4 FogColor;
    float FogStart;
    float FogEnd;
    bool FogEnable;
    bool VertexColorEnable;
    float4 SelectedColor;
};

struct VS_IN
{
    float4 position : POSITION;
    float4 color : COLOR;
    float4 texcoord : TEXCOORD;
};

struct PS_IN
{
    float4 position : SV_POSITION;
    float4 color : COLOR;
    float4 texcoord : TEXCOORD;
    float fogfactor : FOG;
};

Texture2D textureMap;
SamplerState textureSampler;

PS_IN VS(VS_IN input)
{
    PS_IN output = (PS_IN) 0;
	
    output.position = mul(WorldViewProj, input.position);
    output.texcoord = input.texcoord;
    output.fogfactor = saturate((FogEnd - output.position.z) / (FogEnd - FogStart));
    
    float4 finalColor;
    if (dot(SelectedColor, SelectedColor) == 0)
    {
        finalColor = VertexColorEnable ? input.color : float4(1, 1, 1, 1);
        finalColor *= MaterialColor;
    }
    else
    {
        finalColor = SelectedColor;
        finalColor.a = 1.0;
    }
    
    output.color = finalColor;

    return output;
}

float4 PS(PS_IN input) : SV_Target
{
     float4 finalColor = input.color;
     finalColor *= textureMap.Sample(textureSampler, input.texcoord);
 	
   if (FogEnable)
        finalColor.rgb = input.fogfactor * finalColor.rgb + (1.0 - input.fogfactor) * FogColor.rgb;
	
    return finalColor;
}
""";

    internal const string Outline = """
cbuffer data :register(b0)
{
	float4 color;
	// x = outline thickness in pixels
	float4 settings;
};

// Mask of the selected assets, rendered on its own. Any pixel with a non-zero channel belongs to a selected asset.
Texture2D selectionMask : register(t0);

bool IsSelected(int2 pixel, uint2 dimensions)
{
	if (pixel.x < 0 || pixel.y < 0 || pixel.x >= (int)dimensions.x || pixel.y >= (int)dimensions.y)
		return false;
	return any(selectionMask.Load(int3(pixel, 0)) > 0);
}

// Fullscreen triangle generated from the vertex ID, no vertex buffer needed
float4 VS(uint id : SV_VertexID) : SV_POSITION
{
	float2 uv = float2((id << 1) & 2, id & 2);
	return float4(uv * float2(2, -2) + float2(-1, 1), 0, 1);
}

float4 PS(float4 position : SV_POSITION) : SV_Target
{
	int2 pixel = int2(position.xy);
	uint2 dimensions;
	selectionMask.GetDimensions(dimensions.x, dimensions.y);

	if (IsSelected(pixel, dimensions))
		discard;

	int radius = (int)settings.x;

	[loop]
	for (int y = -radius; y <= radius; y++)
	{
		[loop]
		for (int x = -radius; x <= radius; x++)
		{
			if (x * x + y * y > radius * radius)
				continue;
			if (IsSelected(pixel + int2(x, y), dimensions))
				return color;
		}
	}

	discard;
	return color;
}
""";

}
