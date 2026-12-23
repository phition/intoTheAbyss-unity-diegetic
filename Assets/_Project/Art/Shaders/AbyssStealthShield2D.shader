Shader "LimboTales/AbyssStealthShield2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Mode ("Mode (0=Stealth, 1=Shield)", Range(0, 1)) = 0
        _RimColor ("Rim Color", Color) = (0.22, 0.85, 0.96, 1)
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
            float _Mode;
            fixed4 _RimColor;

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
                float dist = length(i.uv - 0.5) * 2.0;
                float rim = smoothstep(0.55, 0.95, dist);
                if (_Mode < 0.5)
                {
                    // Stealth: translucent silhouette + cyan rim
                    col.a *= 0.52;
                    col.rgb = lerp(col.rgb, _RimColor.rgb, rim * 0.75);
                }
                else
                {
                    // Shield: crisp hex-grid shimmer overlay + rim
                    float hx = abs(sin(i.uv.x * 36.0) * cos(i.uv.y * 30.0));
                    float grid = smoothstep(0.72, 0.95, hx);
                    col.rgb = lerp(col.rgb, _RimColor.rgb, saturate(rim * 0.65 + grid * 0.35));
                }
                return col;
            }
            ENDCG
        }
    }
}
