// Max-Setting Summoner's Rift ground shader for URP:
// - Adaptive 3x3 micro-sharpening to keep carved stone & moss razor crisp up close
// - Soft 4K URP directional shadows + full per-pixel dynamic Point Lights (braziers, spells, fountain)
// - Subtle animated specular shimmer across the mid-lane river water
// - Smooth atmospheric fog with zero cutout noise or dithering
Shader "Moba/Ground"
{
    Properties
    {
        _MainTex("Terrain Map", 2D) = "white" {}
        _Brightness("Brightness", Float) = 0.96
        _Saturation("Saturation", Float) = 1.14
        _Contrast("Contrast", Float) = 1.09
        _Sharpen("Detail Sharpen", Range(0.0, 1.0)) = 0.24
        _ShadowTint("Shadow Tint", Color) = (0.36, 0.43, 0.56, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Brightness;
                half _Saturation;
                half _Contrast;
                half _Sharpen;
                half4 _ShadowTint;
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
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 cCenter = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                // Clamped anti-ringing unsharp mask attenuated by UV footprint: razor-crisp stone/moss up close, zero halos or grain
                float2 tx = _MainTex_TexelSize.xy * 1.05;
                half3 cBlur = (
                    SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(tx.x, 0)).rgb +
                    SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(tx.x, 0)).rgb +
                    SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv + float2(0, tx.y)).rgb +
                    SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv - float2(0, tx.y)).rgb
                ) * 0.25h;
                half3 sharpDelta = clamp(cCenter - cBlur, half3(-0.075h, -0.075h, -0.075h), half3(0.075h, 0.075h, 0.075h));
                float groundFootprint = length(fwidth(input.uv)) / max(1e-5, length(_MainTex_TexelSize.xy));
                half aaSharpen = (half)(1.0 / (1.0 + max(0.0, groundFootprint - 1.0) * 0.65));
                half3 texRgb = saturate(cCenter + sharpDelta * (_Sharpen * aaSharpen));

                half luma = dot(texRgb, half3(0.299h, 0.587h, 0.114h));
                half3 color = lerp(half3(luma, luma, luma), texRgb, _Saturation);
                color = pow(max(color, half3(0.0001h, 0.0001h, 0.0001h)), _Contrast) * _Brightness;

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = saturate(mainLight.shadowAttenuation);
                color *= lerp(_ShadowTint.rgb, half3(1.0h, 1.0h, 1.0h), shadow);

                // Subtle animated river water glint along the blue-teal river bed
                half waterMask = saturate((texRgb.b - texRgb.r * 1.14h) * 6.0h) * saturate((texRgb.b - texRgb.g * 0.90h) * 5.0h);
                if (waterMask > 0.02h)
                {
                    float wave = sin(input.positionWS.x * 2.1 + _Time.y * 1.9) * cos(input.positionWS.z * 2.4 - _Time.y * 1.4);
                    half glint = pow(saturate(wave * 0.5h + 0.5h), 4.0h) * 0.16h * waterMask * shadow;
                    color += half3(0.55h, 0.85h, 1.0h) * glint;
                }

                // Full dynamic URP additional lights (brazier torches, fountain glow, flying spells!)
                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                float3 upNormal = float3(0.0, 1.0, 0.0);
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, input.positionWS);
                    half ndl = saturate(dot(upNormal, addLight.direction) * 0.75h + 0.25h);
                    color += texRgb * addLight.color * (addLight.distanceAttenuation * ndl * 0.72h);
                }
                #endif

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
