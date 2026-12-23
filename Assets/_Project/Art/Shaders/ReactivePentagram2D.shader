Shader "Custom/ReactivePentagram2D"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Base Tint", Color) = (1, 1, 1, 1)
        [HDR] _SurgeColor ("Surge HDR Color", Color) = (1.8, 1.4, 0.4, 1)
        _SurgeAmount ("Surge Amount", Range(0, 1)) = 0
        _ChargeWave ("Charge Wave Radius", Range(0, 1.25)) = 0
        _RotationSpeed ("Rotation Speed", Float) = 0.12
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "Universal2D"
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _SurgeColor;
                float _SurgeAmount;
                float _ChargeWave;
                float _RotationSpeed;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float angle = _Time.y * _RotationSpeed;
                float s = sin(angle);
                float c = cos(angle);
                float2 centered = IN.uv - float2(0.5, 0.5);
                float2 rotUv = float2(centered.x * c - centered.y * s, centered.x * s + centered.y * c) + float2(0.5, 0.5);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rotUv);
                half4 col = tex * IN.color;

                float r = length(centered) * 2.0;
                float wave = smoothstep(0.24, 0.0, abs(r - _ChargeWave)) * _SurgeAmount;
                float blendAmt = saturate(_SurgeAmount * 0.45 + wave);
                col.rgb = lerp(col.rgb, _SurgeColor.rgb, blendAmt);
                col.rgb += _SurgeColor.rgb * (wave * 0.65) * tex.a;
                return col;
            }
            ENDHLSL
        }
    }
}
