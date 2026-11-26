// Smooth additive luminous VFX shader for URP: renders glowing spells, Sonic Wave,
// Yasuo Wind Wall curtains, Zed Shadow Slash energy, and mid-lane brazier flames
// without muddy opacity or harsh cutouts.
Shader "Moba/FxAdditive"
{
    Properties
    {
        _MainTex("Sprite", 2D) = "white" {}
        _Flash("Hit Flash", Float) = 0
        _Tint("Tint Color", Color) = (1, 1, 1, 1)
        _TintAmount("Tint Amount", Float) = 0
        _Dither("Fade Amount", Float) = 0
        _Intensity("Glow Intensity", Float) = 1.38
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+5" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Flash;
                half4 _Tint;
                half _TintAmount;
                half _Dither;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = texel.a * (1.0h - saturate(_Dither));
                if (alpha < 0.004h)
                {
                    discard;
                }

                half3 color = lerp(texel.rgb, _Tint.rgb, saturate(_TintAmount));
                color = lerp(color, half3(1, 1, 1), saturate(_Flash));
                // Luminous HDR hot-core boost feeds URP Selective Bloom for silky League spell glow while keeping crisp edges
                half luma = dot(color, half3(0.299h, 0.587h, 0.114h));
                half hotBoost = 1.0h + smoothstep(0.52h, 1.0h, luma) * 0.48h;
                color *= _Intensity * hotBoost;
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
