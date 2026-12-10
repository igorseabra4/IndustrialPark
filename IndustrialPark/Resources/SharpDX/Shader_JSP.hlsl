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
    float AlphaDiscard;
    bool LightmapEnable;
};

struct VS_IN
{
    float4 position : POSITION;
    float4 color : COLOR;
    float4 texcoord : TEXCOORD;
    float2 lightmapCoord : TEXCOORD1;
};

struct PS_IN
{
    float4 position : SV_POSITION;
    float4 color : COLOR;
    float4 texcoord : TEXCOORD;
    float2 lightmapCoord : TEXCOORD1;
    float fogfactor : FOG;
};

Texture2D textureMap : register(t0);
Texture2D lightmap : register(t1);
SamplerState textureSampler : register(s0);
SamplerState lightmapSampler : register(s1);

PS_IN VS(VS_IN input)
{
    PS_IN output = (PS_IN) 0;
	
    output.position = mul(WorldViewProj, input.position);
    output.texcoord = input.texcoord;
    output.lightmapCoord = input.lightmapCoord;
    output.fogfactor = saturate((FogEnd - output.position.z) / (FogEnd - FogStart));
    
    float4 finalColor;
    if (dot(SelectedColor, SelectedColor) == 0)
    {
        finalColor = VertexColorEnable ? input.color : (LightmapEnable ? float4(0, 0, 0, 1) : float4(1, 1, 1, 1));
    }
    else
    {
        finalColor = SelectedColor;
        finalColor.a = 1.0;
    }
    
    output.color = finalColor;

    return output;
}

float4 FinishPS(PS_IN input, float4 texel)
{
     float4 finalColor = input.color;
     if (dot(SelectedColor, SelectedColor) == 0)
     {
         if (LightmapEnable)
             finalColor.rgb = saturate(finalColor.rgb + lightmap.Sample(lightmapSampler, input.lightmapCoord).rgb);
         finalColor *= MaterialColor;
     }
     finalColor *= texel;

    if (finalColor.a <= 0.0 || finalColor.a < AlphaDiscard)
        discard;

   if (FogEnable)
        finalColor.rgb = input.fogfactor * finalColor.rgb + (1.0 - input.fogfactor) * FogColor.rgb;

    return finalColor;
}

float4 PS(PS_IN input) : SV_Target
{
    return FinishPS(input, textureMap.Sample(textureSampler, input.texcoord));
}

float4 PS_Dual(PS_IN input) : SV_Target
{
    float4 baseColor = input.color * MaterialColor * textureMap.Sample(textureSampler, input.texcoord);
    if (baseColor.a <= 0.0 || baseColor.a < AlphaDiscard)
        discard;
    float4 color = lightmap.Sample(lightmapSampler, input.lightmapCoord);
    if (FogEnable)
        color.rgb = input.fogfactor * color.rgb + (1.0 - input.fogfactor) * FogColor.rgb;
    return color;
}