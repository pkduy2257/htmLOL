// Authentic League of Legends Matte Hand-Painted Character/Unit/Structure Shader [STEP-06D]
// - Strictly Matte Hand-Painted: Specular = 0, Smoothness = 0, ZERO white Fresnel rim washout
// - Preserves original Riot diffuse hand-painted textures (sRGB -> Linear) faithfully
// - Supports Brush Conceal dimming/dither (_BrushConceal), Hit Flash (_Flash), Hover Target Outline (_OutlineGlow)
// - Includes ShadowCaster & DepthOnly passes for accurate URP Soft Particles & shadows (zero XRay self-occlusion!)
Shader "Moba/RiotCharacter"
{
    Properties
    {
        [MainTexture] _BaseMap("Diffuse Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.4
        _ShadeColor("Shadow Tint", Color) = (0.38, 0.44, 0.56, 1)
        _ShadowDepth("Shadow Depth", Range(0.0, 1.0)) = 0.30
        _Emission("Self Emission", Float) = 0
        _Flash("Hit Flash", Float) = 0
        _BrushConceal("Brush Conceal (0..1)", Range(0.0, 1.0)) = 0
        _OutlineColor("Target Hover Outline Color", Color) = (1.0, 0.14, 0.10, 1)
        _OutlineGlow("Target Hover Outline Strength", Float) = 0
        _XRayColor("X-Ray Silhouette Color", Color) = (0.18, 0.68, 1.0, 1)
        _XRayAlpha("X-Ray Alpha", Range(0.0, 1.0)) = 0
        _StencilRef("Stencil Ref (2 = Champion)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff;
            half4 _ShadeColor;
            half _ShadowDepth;
            half _Emission;
            half _Flash;
            half _BrushConceal;
            half4 _OutlineColor;
            half _OutlineGlow;
            half4 _XRayColor;
            half _XRayAlpha;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 _MobaAmbientSky;
            half4 _MobaAmbientGround;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float4 shadowCoord : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.shadowCoord = GetShadowCoord(pos);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                clip(texColor.a - _Cutoff);

                // League Brush Conceal: subtle screen-door stealth dither + cool stealth tint when standing inside brush
                if (_BrushConceal > 0.05h)
                {
                    float2 sp = floor(input.positionCS.xy);
                    float checker = fmod(sp.x + sp.y, 2.0);
                    if (_BrushConceal > 0.55h && checker > 0.5 && fmod(sp.x, 2.0) > 0.5)
                    {
                        discard;
                    }
                }

                half3 albedo = texColor.rgb * _BaseColor.rgb;
                float3 normal = normalize(input.normalWS);

                Light light = GetMainLight(input.shadowCoord);

                // Pure Matte Hand-Painted shading (Specular = 0, Smoothness = 0, ZERO white Fresnel!)
                half ndl = dot(normal, light.direction) * 0.5h + 0.5h;
                half castShadow = lerp(0.80h, 1.0h, light.shadowAttenuation);
                half formLit = smoothstep(0.08h, 0.96h, ndl) * castShadow;

                half3 shadowSide = lerp(_ShadeColor.rgb, half3(1.0h, 1.0h, 1.0h), 1.0h - _ShadowDepth);
                half3 direct = lerp(shadowSide, half3(1.04h, 1.01h, 0.96h), formLit) * light.color;
                half3 hemi = lerp(_MobaAmbientGround.rgb, _MobaAmbientSky.rgb, normal.y * 0.5h + 0.5h);

                half3 color = albedo * (direct * 0.78h + hemi * 0.52h);

                if (_BrushConceal > 0.01h)
                {
                    color = lerp(color, color * half3(0.56h, 0.68h, 0.78h), saturate(_BrushConceal));
                }

                if (_OutlineGlow > 0.01h)
                {
                    float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    half edge = pow(1.0h - saturate(dot(normal, viewDir)), 3.2h);
                    color += _OutlineColor.rgb * (edge * _OutlineGlow * 1.15h);
                }

                color += albedo * _Emission;
                // STEP-06D.2: Subtle warm hit highlight preserving 100% hand-painted armor detail (zero white/grey washout!)
                half flashAmt = saturate(_Flash);
                color = color * (1.0h + flashAmt * 0.22h) + half3(0.05h, 0.04h, 0.02h) * flashAmt;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                posWS = ApplyShadowBias(posWS, normWS, _LightDirection);
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
