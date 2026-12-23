Shader "LimboTales/AbyssRarityHologram"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _ShimmerColor ("Shimmer Color", Color) = (1, 0.86, 0.45, 0.55)
        _Speed ("Speed", Range(0, 6)) = 1.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _ShimmerColor;
            float _Speed;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = tex2D(_MainTex, i.uv) * i.color;
                float bandPos = frac(_Time.y * _Speed * 0.25);
                float diag = (i.uv.x * 0.65 + i.uv.y * 0.35);
                float sheen = smoothstep(0.14, 0.0, abs(diag - bandPos));
                float scan = 0.94 + 0.06 * sin(i.uv.y * 120.0);
                col.rgb = col.rgb * scan + _ShimmerColor.rgb * sheen * _ShimmerColor.a * col.a;
                return col;
            }
            ENDCG
        }
    }
}
