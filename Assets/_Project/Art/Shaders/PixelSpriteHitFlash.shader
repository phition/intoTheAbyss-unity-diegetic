Shader "LimboTales/URP 2D/PixelSpriteHitFlash"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        _FlashColor("Flash Color", Color) = (1, 1, 1, 1)
        _FlashAmount("Flash Amount", Range(0, 1)) = 0
        _OutlineColor("Outline Color", Color) = (1, 0.85, 0.3, 1)
        _OutlineAlpha("Outline Alpha", Range(0, 1)) = 0
        _DissolveAmount("Dissolve Amount", Range(0, 1)) = 0
        _DissolveEdgeColor("Dissolve Edge Color", Color) = (0.95, 0.25, 0.45, 1)
        _StatusTintColor("Status Tint Color", Color) = (1, 1, 1, 1)
        _StatusTintAmount("Status Tint Amount", Range(0, 1)) = 0
        _RimColor("2D Rim Color", Color) = (1, 0.85, 0.55, 1)
        _RimIntensity("2D Rim Intensity", Range(0, 1.5)) = 0

        [HideInInspector] _Color("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment LitFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FlashColor;
                half _FlashAmount;
                half4 _OutlineColor;
                half _OutlineAlpha;
                half _DissolveAmount;
                half4 _DissolveEdgeColor;
                half4 _StatusTintColor;
                half _StatusTintAmount;
                half4 _RimColor;
                half _RimIntensity;
            CBUFFER_END

            half Hash21(half2 p)
            {
                half2 cell = floor(p);
                return frac(sin(dot(cell, half2(127.1, 311.7))) * 43758.5453);
            }

            half4 ApplyPixelEffects(half4 baseCol, float2 uv)
            {
                if (_OutlineAlpha > 0.01h && baseCol.a < 0.1h && _DissolveAmount < 0.02h)
                {
                    float2 ts = _MainTex_TexelSize.xy;
                    half aN = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, ts.y)).a;
                    half aS = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(0, ts.y)).a;
                    half aE = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(ts.x, 0)).a;
                    half aW = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(ts.x, 0)).a;
                    if (max(max(aN, aS), max(aE, aW)) > 0.25h)
                    {
                        return half4(_OutlineColor.rgb * 1.35h, _OutlineAlpha);
                    }
                }

                if (baseCol.a > 0.01h)
                {
                    if (_RimIntensity > 0.01h && baseCol.a > 0.1h)
                    {
                        half rimN = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(-_MainTex_TexelSize.x, _MainTex_TexelSize.y)).a;
                        if (rimN < 0.1h)
                        {
                            baseCol.rgb += _RimColor.rgb * (_RimIntensity * 0.55h);
                        }
                    }
                    baseCol.rgb = lerp(baseCol.rgb, baseCol.rgb * _StatusTintColor.rgb * 1.25h, saturate(_StatusTintAmount));

                    if (_DissolveAmount > 0.01h)
                    {
                        half noise = Hash21(uv * max(_MainTex_TexelSize.zw, float2(32.0, 32.0)));
                        half cutoff = _DissolveAmount;
                        if (noise < cutoff)
                        {
                            discard;
                        }
                        if (noise < cutoff + 0.12h)
                        {
                            baseCol.rgb = _DissolveEdgeColor.rgb * 1.8h;
                        }
                    }

                    baseCol.rgb = lerp(baseCol.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                }

                return baseCol;
            }

            Varyings LitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 LitFragment(Varyings input) : SV_Target
            {
                half4 lit = CommonLitFragment(input, input.color);
                return ApplyPixelEffects(lit, input.uv);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment NormalsRenderingFragment

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FlashColor;
                half _FlashAmount;
                half4 _OutlineColor;
                half _OutlineAlpha;
                half _DissolveAmount;
                half4 _DissolveEdgeColor;
                half4 _StatusTintColor;
                half _StatusTintAmount;
                half4 _RimColor;
                half _RimIntensity;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 NormalsRenderingFragment(Varyings input) : SV_Target
            {
                SetUpSpriteInstanceProperties();
                return CommonNormalsFragment(input, input.color);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue" = "Transparent" "RenderType" = "Transparent" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FlashColor;
                half _FlashAmount;
                half4 _OutlineColor;
                half _OutlineAlpha;
                half _DissolveAmount;
                half4 _DissolveEdgeColor;
                half4 _StatusTintColor;
                half _StatusTintAmount;
                half4 _RimColor;
                half _RimIntensity;
            CBUFFER_END

            half Hash21U(half2 p)
            {
                half2 cell = floor(p);
                return frac(sin(dot(cell, half2(127.1, 311.7))) * 43758.5453);
            }

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                half4 col = CommonUnlitFragment(input, input.color);
                if (_OutlineAlpha > 0.01h && col.a < 0.1h && _DissolveAmount < 0.02h)
                {
                    float2 ts = _MainTex_TexelSize.xy;
                    half aN = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0, ts.y)).a;
                    half aS = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(0, ts.y)).a;
                    half aE = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(ts.x, 0)).a;
                    half aW = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(ts.x, 0)).a;
                    if (max(max(aN, aS), max(aE, aW)) > 0.25h)
                    {
                        return half4(_OutlineColor.rgb * 1.35h, _OutlineAlpha);
                    }
                }
                if (col.a > 0.01h)
                {
                    if (_RimIntensity > 0.01h && col.a > 0.1h)
                    {
                        half rimN = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(-_MainTex_TexelSize.x, _MainTex_TexelSize.y)).a;
                        if (rimN < 0.1h)
                        {
                            col.rgb += _RimColor.rgb * (_RimIntensity * 0.55h);
                        }
                    }
                    col.rgb = lerp(col.rgb, col.rgb * _StatusTintColor.rgb * 1.25h, saturate(_StatusTintAmount));
                    if (_DissolveAmount > 0.01h)
                    {
                        half noise = Hash21U(input.uv * max(_MainTex_TexelSize.zw, float2(32.0, 32.0)));
                        if (noise < _DissolveAmount) discard;
                        if (noise < _DissolveAmount + 0.12h) col.rgb = _DissolveEdgeColor.rgb * 1.8h;
                    }
                    col.rgb = lerp(col.rgb, _FlashColor.rgb, saturate(_FlashAmount));
                }
                return col;
            }
            ENDHLSL
        }
    }
}
