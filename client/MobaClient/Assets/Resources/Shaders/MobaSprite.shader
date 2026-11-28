// Smooth alpha-blended sprite & VFX shader for URP: zero Bayer dithering, zero harsh alpha cutout.
// Supports smooth fade via _Dither (mapped to continuous opacity fade 1 - _Dither), tinting, and hit flash
// so official Riot Ability VFX, foliage, shadows, and energy rings render silky-smooth without grain.
Shader "Moba/Sprite"
{
    Properties
    {
        _MainTex("Sprite", 2D) = "white" {}
        _Flash("Hit Flash", Float) = 0
        _Tint("Tint Color", Color) = (1, 1, 1, 1)
        _TintAmount("Tint Amount", Float) = 0
        _Dither("Fade Amount", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Offset -2, -2
            Blend SrcAlpha OneMinusSrcAlpha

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
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half alpha = texel.a * input.color.a * (1.0h - saturate(_Dither));
                if (alpha < 0.004h)
                {
                    discard;
                }

                half3 color = lerp(texel.rgb, _Tint.rgb, saturate(_TintAmount)) * input.color.rgb;
                color = lerp(color, half3(1, 1, 1), saturate(_Flash));
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
