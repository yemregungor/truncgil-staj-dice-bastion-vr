// DiceSiege (20): die face panel (amber-core die). PaletteLit's lighting (wrapped Lambert + SH ambient + main light
// shadow, PaletteCommon) on a regular bilinear texture (the face icon), so the face reads like the flat palette world.
// Emission map x _EmissionColor is additive like URP Lit's: DieFaces sets _EmissionColor per submesh through a
// MaterialPropertyBlock (base glow + buff, whole face).
// _GlowColor (level glow + Steady highlight, face colour x strength, also per submesh): the palette v1 face colours are
// saturated (Plasma Blast red has no green / blue), so adding more of the face's own colour cannot brighten the panel.
// Instead it lights the panel's dark border ring and its side walls (UV ring, d = max|uv - 0.5| > _RingInner):
// level 1 dark frame, level 2 lit frame, level 3 lit + pulse; the panel keeps its colour.
// Spill: whatever goes past 1 spills a little into all channels (towards white), so a lit frame reads "hot".
Shader "DiceSiege/DieFace"
{
    Properties
    {
        [MainTexture] _BaseMap ("Face texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _EmissionMap ("Emission map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission (additive, x map)", Color) = (0, 0, 0, 1)
        [HDR] _GlowColor ("Level glow (border ring)", Color) = (0, 0, 0, 1)
        _RingInner ("Border ring starts at |uv - 0.5|", Range(0.3, 0.5)) = 0.39
        _RingGain ("Border ring glow gain", Range(0, 2)) = 1
        _Wrap ("Light wrap", Range(0, 1)) = 0.35
        _Spill ("Overflow to white", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float4 _EmissionMap_ST;
            half4 _EmissionColor;
            half4 _GlowColor;
            half _RingInner;
            half _RingGain;
            half _Wrap;
            half _Spill;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "PaletteCommon.hlsl"

            TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.normalWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 col = PaletteShade(albedo, i.positionWS, n, _Wrap);
                col += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                float2 q = abs(i.uv - 0.5);
                half ring = smoothstep(_RingInner - 0.012, _RingInner, max(q.x, q.y));
                col += ring * _GlowColor.rgb * _RingGain;
                half over = max(max(col.r, col.g), col.b) - 1.0h;
                col += saturate(over) * _Spill;
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 pw = TransformObjectToWorld(input.positionOS.xyz);
                float3 nw = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 ld = normalize(_LightPosition - pw);
            #else
                float3 ld = _LightDirection;
            #endif
                float4 pc = TransformWorldToHClip(ApplyShadowBias(pw, nw, ld));
            #if UNITY_REVERSED_Z
                pc.z = min(pc.z, UNITY_NEAR_CLIP_VALUE);
            #else
                pc.z = max(pc.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return pc;
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
