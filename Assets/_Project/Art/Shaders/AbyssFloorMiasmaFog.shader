Shader "LimboTales/AbyssFloorMiasmaFog"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FogColor ("Fog Color", Color) = (0.08, 0.03, 0.14, 1)
        _MiasmaAlpha ("Miasma Alpha", Range(0, 1)) = 0.55
        _ScrollSpeed ("Scroll Speed", Range(0, 2)) = 0.18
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
            fixed4 _FogColor;
            float _MiasmaAlpha;
            float _ScrollSpeed;

            float fbmNoise(float2 p)
            {
                float v = 0.0;
                v += 0.55 * (0.5 + 0.5 * sin(p.x * 4.2 + sin(p.y * 3.1)));
                v += 0.30 * (0.5 + 0.5 * cos(p.y * 7.5 - p.x * 2.7));
                v += 0.15 * (0.5 + 0.5 * sin((p.x + p.y) * 11.3));
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _ScrollSpeed;
                float n = fbmNoise(i.uv + float2(t, -t * 0.4));
                float alpha = saturate(n * _MiasmaAlpha * i.color.a);
                return fixed4(_FogColor.rgb * (0.7 + 0.5 * n), alpha);
            }
            ENDCG
        }
    }
}
