Shader "LimboTales/AbyssCorruptionTentacles"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _CorruptionColor ("Corruption Rim", Color) = (0.42, 0.12, 0.69, 1)
        _DistortStrength ("Distort Strength", Range(0, 0.05)) = 0.012
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 2.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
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
            fixed4 _CorruptionColor;
            float _DistortStrength;
            float _PulseSpeed;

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
                float t = _Time.y * _PulseSpeed;
                float2 warp = float2(sin(i.uv.y * 18.0 + t), cos(i.uv.x * 16.0 - t * 0.8)) * _DistortStrength;
                fixed4 col = tex2D(_MainTex, i.uv + warp) * i.color;
                float edge = smoothstep(0.05, 0.45, length(i.uv - 0.5) * 2.0);
                float pulse = 0.5 + 0.5 * sin(t + i.uv.y * 10.0);
                col.rgb = lerp(col.rgb, _CorruptionColor.rgb, edge * pulse * 0.65);
                return col;
            }
            ENDCG
        }
    }
}
