Shader "LimboTales/AbyssPurifyDissolve"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _DissolveThreshold ("Dissolve Threshold", Range(0, 1)) = 0.0
        _EdgeColor ("Golden Edge", Color) = (1, 0.84, 0.31, 1)
        _EdgeWidth ("Edge Width", Range(0.01, 0.25)) = 0.08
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
            float _DissolveThreshold;
            fixed4 _EdgeColor;
            float _EdgeWidth;

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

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
                float n = hash21(floor(i.uv * 48.0));
                if (n < _DissolveThreshold) discard;
                float edge = 1.0 - smoothstep(_DissolveThreshold, _DissolveThreshold + _EdgeWidth, n);
                col.rgb = lerp(col.rgb, _EdgeColor.rgb * 1.4, edge * step(0.001, _DissolveThreshold));
                return col;
            }
            ENDCG
        }
    }
}
