// DiceSiege (17): unlit space backdrop for the large plane under the station.
// RGB = nebula + stars, A = star mask (tileable). A second, finer star layer drifts slowly for depth.
// Time comes from the global _DS_SpaceTime (SpaceClock, Play mode only), so the stars stay still in the editor.
Shader "DiceSiege/SpaceBackground"
{
    Properties
    {
        [MainTexture] _BaseMap ("Space (RGB nebula+stars, A star mask)", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Layer2Scale ("Second star layer scale", Float) = 2.7
        _Layer2Color ("Second star layer color", Color) = (0.55, 0.6, 0.75, 1)
        _Drift ("Drift speed (uv/s)", Vector) = (0.0015, 0.0008, 0.003, -0.002)
        _Twinkle ("Twinkle amount", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" }
        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float _DS_SpaceTime;   // global, set by SpaceClock
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _Tint;
                float _Layer2Scale;
                half4 _Layer2Color;
                float4 _Drift;
                half _Twinkle;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float t = _DS_SpaceTime;
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv + _Drift.xy * t);
                half b = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv * _Layer2Scale + _Drift.zw * t + 0.37).a;
                half tw = 1.0h - _Twinkle + _Twinkle * (0.5h + 0.5h * sin(t * 1.7 + i.uv.x * 91.0 + i.uv.y * 57.0));
                half3 col = a.rgb * _Tint.rgb + b * tw * _Layer2Color.rgb;
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
