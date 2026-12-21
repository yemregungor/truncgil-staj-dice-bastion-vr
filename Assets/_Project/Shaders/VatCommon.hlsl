// DiceSiege (16, step 4): vertex animation texture sampling. Positions / normals baked by Editor/VatBaker.cs
// (one texel column per vertex, one row per frame, RGBAHalf, model-root space). uv2.x = (vertex index + 0.5) / width.
// Per instance (MaterialPropertyBlock + GPU instancing): _VatClip = (start row, frame count, fps, loop 0/1),
// _VatState = (start time in _Time.y, start frame, speed, unused). Frames are interpolated linearly.
#ifndef DICESIEGE_VAT_COMMON
#define DICESIEGE_VAT_COMMON

TEXTURE2D(_VatPos); SAMPLER(sampler_VatPos);
TEXTURE2D(_VatNrm);

UNITY_INSTANCING_BUFFER_START(VatProps)
    UNITY_DEFINE_INSTANCED_PROP(float4, _VatClip)
    UNITY_DEFINE_INSTANCED_PROP(float4, _VatState)
    UNITY_DEFINE_INSTANCED_PROP(half4, _BaseColor)
    UNITY_DEFINE_INSTANCED_PROP(half4, _EmissionColor)
UNITY_INSTANCING_BUFFER_END(VatProps)

void VatSample(float u, out float3 positionOS, out float3 normalOS)
{
    float4 clip = UNITY_ACCESS_INSTANCED_PROP(VatProps, _VatClip);
    float4 st = UNITY_ACCESS_INSTANCED_PROP(VatProps, _VatState);
    float frames = max(clip.y, 1.0);
    float f = st.y + (_Time.y - st.x) * st.z * clip.z;
    float f0, f1;
    if (clip.w > 0.5)
    {
        f = f - frames * floor(f / frames);
        f0 = floor(f);
        f1 = f0 + 1.0;
        f1 = f1 >= frames ? 0.0 : f1;
    }
    else
    {
        f = clamp(f, 0.0, frames - 1.0);
        f0 = floor(f);
        f1 = min(f0 + 1.0, frames - 1.0);
    }
    float t = f - f0;
    float texelV = _VatPos_TexelSize.y;
    float2 uv0 = float2(u, (clip.x + f0 + 0.5) * texelV);
    float2 uv1 = float2(u, (clip.x + f1 + 0.5) * texelV);
    positionOS = lerp(SAMPLE_TEXTURE2D_LOD(_VatPos, sampler_VatPos, uv0, 0).xyz,
                      SAMPLE_TEXTURE2D_LOD(_VatPos, sampler_VatPos, uv1, 0).xyz, t);
    normalOS = normalize(lerp(SAMPLE_TEXTURE2D_LOD(_VatNrm, sampler_VatPos, uv0, 0).xyz,
                              SAMPLE_TEXTURE2D_LOD(_VatNrm, sampler_VatPos, uv1, 0).xyz, t));
}

#endif
