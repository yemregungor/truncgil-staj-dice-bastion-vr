// DiceSiege palette lighting (16). Shared by PaletteLit and PaletteVAT.
#ifndef DICESIEGE_PALETTE_COMMON
#define DICESIEGE_PALETTE_COMMON

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);

// Albedo from the palette, optional world-space detail (dominant-axis projection, one sample).
// 17: palette alpha = self-lit strength (glow rows: neon strips, lamps, visors); detail is not applied to them.
half3 PaletteAlbedo(float2 uv, float3 positionWS, half3 normalWS, half3 tint, float detailScale, half detailStrength, out half glow)
{
    half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
    glow = s.a;
    half3 albedo = s.rgb * tint;
    if (detailStrength > 0.001h)
    {
        float3 an = abs(normalWS);
        float2 duv = (an.y >= an.x && an.y >= an.z) ? positionWS.xz : ((an.x >= an.z) ? positionWS.zy : positionWS.xy);
        half d = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, duv / max(detailScale, 0.01)).r;
        albedo *= lerp(1.0h, d * 2.0h, detailStrength * (1.0h - glow));
    }
    return albedo;
}

// Wrapped Lambert main light + SH ambient (RenderSettings) + optional realtime shadow.
half3 PaletteShade(half3 albedo, float3 positionWS, half3 normalWS, half wrap)
{
    float4 shadowCoord = TransformWorldToShadowCoord(positionWS);
    Light mainLight = GetMainLight(shadowCoord);
    half ndl = dot(normalWS, mainLight.direction);
    half diffuse = saturate((ndl + wrap) / (1.0h + wrap)) * mainLight.shadowAttenuation;
    half3 ambient = SampleSH(normalWS);
    return albedo * (ambient + mainLight.color * diffuse);
}

// 17: self-lit pixels bypass lighting (unlit, x glowIntensity) -> neon without bloom.
half3 PaletteComposite(half3 litColor, half3 albedo, half glow, half glowIntensity)
{
    return lerp(litColor, albedo * glowIntensity, glow);
}

#endif
