// 35: ağ parçacıkları (FxSystem; Glacier'ın buz kristalleri, Mesh_IceSpike). Işıksız, opak: doku × vertex rengi × ton.
// FxParticle'dan farkı: derinlik yazar, arka yüzü keser (kristalin yüzleri birbirinin üstüne çizilmesin). Yüz tonları
// dokudan (T_Fx_Facet: ağın her yüzü bir bandı örnekler), renk parçacıktan. LightMode etiketi yok: URP bunu
// SRPDefaultUnlit olarak çizer (FxParticle gibi). Mobil: tek doku, tek geçiş.
Shader "DiceSiege/FxMesh"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Geometry+50" "IgnoreProjector"="True" "RenderType"="Opaque" }
        Cull Back Lighting Off ZWrite On ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
