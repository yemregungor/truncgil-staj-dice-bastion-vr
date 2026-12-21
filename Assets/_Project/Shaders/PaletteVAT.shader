// DiceSiege (16, step 4): PaletteLit + vertex animation textures (crowd enemies, GPU instanced).
// Tint (_BaseColor, frozen) and hit flash (_EmissionColor) are per instance, like the clip state.
Shader "DiceSiege/PaletteVAT"
{
    Properties
    {
        [MainTexture] _BaseMap ("Palette", 2D) = "white" {}
        _DetailMap ("Detail (grey, 0.5 = neutral)", 2D) = "grey" {}
        _DetailScale ("Detail tile size (m)", Float) = 4
        _DetailStrength ("Detail strength", Range(0, 1)) = 0
        _Wrap ("Light wrap", Range(0, 1)) = 0.35
        _GlowIntensity ("Self-lit intensity (palette alpha)", Range(0, 4)) = 1.6
        [NoScaleOffset] _VatPos ("VAT positions", 2D) = "black" {}
        [NoScaleOffset] _VatNrm ("VAT normals", 2D) = "black" {}
        [MainColor] _BaseColor ("Tint (per instance)", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission (per instance)", Color) = (0, 0, 0, 1)
        _VatClip ("Clip (start, frames, fps, loop)", Vector) = (0, 1, 30, 1)
        _VatState ("State (time0, frame0, speed, -)", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _DetailMap_ST;
            float _DetailScale;
            half _DetailStrength;
            half _Wrap;
            half _GlowIntensity;
            float4 _VatPos_TexelSize;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "PaletteCommon.hlsl"
            #include "VatCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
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
                float3 pos, nrm;
                VatSample(input.uv2.x, pos, nrm);
                VertexPositionInputs p = GetVertexPositionInputs(pos);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(nrm);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.normalWS);
                half4 tint = UNITY_ACCESS_INSTANCED_PROP(VatProps, _BaseColor);
                half4 emission = UNITY_ACCESS_INSTANCED_PROP(VatProps, _EmissionColor);
                half glow;
                half3 albedo = PaletteAlbedo(i.uv, i.positionWS, n, tint.rgb, _DetailScale, _DetailStrength, glow);
                return half4(PaletteComposite(PaletteShade(albedo, i.positionWS, n, _Wrap), albedo, glow, _GlowIntensity) + emission.rgb, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "VatCommon.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 pos, nrm;
                VatSample(input.uv2.x, pos, nrm);
                float3 pw = TransformObjectToWorld(pos);
                float3 nw = TransformObjectToWorldNormal(nrm);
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "VatCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv2 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 pos, nrm;
                VatSample(input.uv2.x, pos, nrm);
                return TransformObjectToHClip(pos);
            }

            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
