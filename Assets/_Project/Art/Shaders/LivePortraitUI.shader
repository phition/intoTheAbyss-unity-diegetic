Shader "LimboTales/UI/LivePortrait"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _BreathAmp ("Breathing Amp", Range(0, 0.03)) = 0.008
        _BreathSpeed ("Breathing Speed", Float) = 2.1
        _SwayAmp ("Hair/Cloak Sway Amp", Range(0, 0.02)) = 0.004
        _SwaySpeed ("Sway Speed", Float) = 1.65
        _SheenStrength ("Golden Sheen Strength", Range(0, 0.5)) = 0.18
        _SheenColor ("Sheen Color", Color) = (1, 0.88, 0.55, 1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15

        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;

            float _BreathAmp;
            float _BreathSpeed;
            float _SwayAmp;
            float _SwaySpeed;
            float _SheenStrength;
            fixed4 _SheenColor;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;

                // Subtle torso breathing & outer edge hair/cloak sway
                float torsoMask = smoothstep(0.18, 0.72, uv.y) * (1.0 - smoothstep(0.75, 0.96, uv.y));
                float edgeMask = smoothstep(0.12, 0.45, abs(uv.x - 0.5)) * smoothstep(0.20, 0.85, uv.y);

                float breathOffset = sin(_Time.y * _BreathSpeed) * _BreathAmp * torsoMask;
                float swayOffset = sin(_Time.y * _SwaySpeed + uv.y * 4.5) * _SwayAmp * edgeMask;

                float2 animUv = float2(
                    clamp(uv.x + swayOffset, 0.001, 0.999),
                    clamp(uv.y + breathOffset, 0.001, 0.999)
                );

                half4 color = (tex2D(_MainTex, animUv) + _TextureSampleAdd) * IN.color;

                // Periodic diagonal gold specular sheen sweep (~4.5s loop)
                float phase = frac(_Time.y / 4.5) * 3.2 - 1.0;
                float diag = (uv.x * 0.75 + uv.y * 0.55) - phase;
                float sheen = exp(-diag * diag * 160.0) * _SheenStrength;
                color.rgb += _SheenColor.rgb * sheen * color.a;

                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip (color.a - 0.001);
                #endif

                color.rgb *= color.a;
                return color;
            }
            ENDCG
        }
    }
}
