// Lightweight 1-Pass hand-painted League of Legends environment/structure/minion shader for URP WebGL:
// - Eliminates redundant InkingOutline & XRaySilhouette passes (saves ~66% DrawCalls & Vertex load on Map11/Structures/Minions)
// - 100% SRP Batcher compatible (single shared CBUFFER_START(UnityPerMaterial) in HLSLINCLUDE)
// - Optional _MOBA_MICRO_RELIEF keyword (OFF by default on WebGL for fast fragment execution, preserving hand-painted albedo,
//   3-tier shallow river shoreline transitions, League character shading for minions/dummies, Fresnel rim & warm Hit Flash)
Shader "Moba/ToonEnv"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.4
        _VertexColorWeight("Vertex Color Weight", Float) = 0
        _Emission("Emission", Float) = 0
        _Flash("Hit Flash", Float) = 0
        _ShadeColor("Shadow Tint", Color) = (0.34, 0.42, 0.56, 1)
        _ShadowDepth("Shadow Depth", Range(0.0, 1.0)) = 0.52
        _DetailBump("Detail Bump", Range(0.0, 1.5)) = 0.42
        _CavityStrength("Cavity Strength", Range(0.0, 1.0)) = 0.24
        _RimStrength("Rim Strength", Float) = 0.26
        _SpecularStrength("Specular Strength", Range(0.0, 1.0)) = 0.24
        _OutlineColor("Target Outline Color", Color) = (1.0, 0.14, 0.10, 1)
        _OutlineGlow("Target Outline Glow", Float) = 0
        _MossStrength("Biological Moss Strength", Range(0.0, 1.0)) = 0
        _RiverBedEnhance("Riverbed Enhance", Float) = 0
        _IsCharacter("Character Shading Mode", Float) = 0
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
            half _VertexColorWeight;
            half _Emission;
            half _Flash;
            half4 _ShadeColor;
            half _ShadowDepth;
            half _DetailBump;
            half _CavityStrength;
            half _RimStrength;
            half _SpecularStrength;
            half4 _OutlineColor;
            half _OutlineGlow;
            half _MossStrength;
            half _RiverBedEnhance;
            half _IsCharacter;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _MOBA_MICRO_RELIEF
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 _MobaAmbientSky;
            half4 _MobaAmbientGround;
            half _MobaDetailScale;
            half _MobaShadowIntensity;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float2 uv : TEXCOORD4;
            };

            #if defined(_MOBA_MICRO_RELIEF)
            float OrganicField(float2 p)
            {
                float a = sin(p.x * 0.42 + cos(p.y * 0.37) * 1.4);
                float b = cos(p.y * 0.51 - sin(p.x * 0.33) * 1.2);
                float c = sin((p.x + p.y) * 0.27 + 1.1);
                return saturate((a * 0.42 + b * 0.38 + c * 0.20) * 0.5 + 0.5);
            }
            #endif

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                #if defined(_ALPHATEST_ON)
                clip(texColor.a - _Cutoff);
                #endif
                half3 albedo = _BaseColor.rgb * texColor.rgb * lerp(half3(1, 1, 1), input.color.rgb, _VertexColorWeight);

                float3 geomNormal = normalize(input.normalWS);
                half lum = dot(texColor.rgb, half3(0.299h, 0.587h, 0.114h));
                half localSpec = _SpecularStrength;

                #if defined(_MOBA_MICRO_RELIEF)
                    half detailGain = _DetailBump * (_MobaDetailScale > 0.001h ? _MobaDetailScale : 1.0h);
                    float uvFootprint = length(fwidth(input.uv));
                    float aaDetail = 1.0 / (1.0 + uvFootprint * 42.0);
                    float dLumX = ddx((float)lum);
                    float dLumY = ddy((float)lum);
                    float3 dPosX = ddx(input.positionWS);
                    float3 dPosY = ddy(input.positionWS);
                    float3 surfGrad = cross(dPosY, geomNormal) * dLumX + cross(geomNormal, dPosX) * dLumY;
                    float det = dot(dPosX, cross(dPosY, geomNormal));
                    float3 bumpOffset = (abs(det) > 1e-6) ? (surfGrad / (abs(det) + 1e-4)) : float3(0, 0, 0);
                    float bumpLen = length(bumpOffset);
                    if (bumpLen > 0.52)
                    {
                        bumpOffset *= 0.52 / bumpLen;
                    }
                    float3 normal = normalize(geomNormal - bumpOffset * (detailGain * aaDetail * 0.30));

                    half cavityWeight = _CavityStrength * (half)lerp(0.35, 1.0, aaDetail);
                    half cavity = lerp(1.0h - cavityWeight * 0.24h, 1.02h, smoothstep(0.10h, 0.60h, lum));
                    albedo *= cavity;

                    if (_MossStrength > 0.001h)
                    {
                        float2 wp = input.positionWS.xz;
                        float elevatedRock = smoothstep(0.45, 1.35, input.positionWS.y);
                        float upCatch = smoothstep(0.28, 0.76, geomNormal.y);
                        float organicA = OrganicField(wp * 0.95);
                        float patchShape = smoothstep(0.36, 0.78, organicA);
                        half chroma = max(albedo.r, max(albedo.g, albedo.b)) - min(albedo.r, min(albedo.g, albedo.b));
                        half stoneMask = 1.0h - smoothstep(0.22h, 0.42h, chroma);
                        half mossMask = saturate((half)(upCatch * (0.35 + elevatedRock * 0.65) * patchShape) * stoneMask * _MossStrength);
                        half3 mossColor = lerp(half3(0.14h, 0.25h, 0.13h), half3(0.26h, 0.38h, 0.16h), (half)organicA) * lerp(0.76h, 1.12h, lum);
                        albedo = lerp(albedo, mossColor, mossMask * 0.62h);
                        localSpec = lerp(localSpec, 0.04h, mossMask);
                    }
                #else
                    // WebGL Default fast path: zero ddx/ddy derivatives or procedural trig per-pixel, preserving crisp hand-painted cavity
                    float3 normal = geomNormal;
                    half cavity = lerp(1.0h - _CavityStrength * 0.18h, 1.02h, smoothstep(0.10h, 0.60h, lum));
                    albedo *= cavity;
                #endif

                // Wet sunlit riverbed below water line + subtle 12% moss-green desaturation on map grass
                half riverSubmergedMask = 0.0h;
                if (_RiverBedEnhance > 0.5h)
                {
                    half greenDominance = saturate((albedo.g - max(albedo.r, albedo.b)) * 4.5h);
                    if (greenDominance > 0.01h)
                    {
                        half gLuma = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                        half3 mutedMoss = lerp(half3(gLuma, gLuma, gLuma), albedo * half3(0.98h, 0.94h, 0.96h), 0.87h);
                        albedo = lerp(albedo, mutedMoss, greenDominance * 0.85h);
                    }
                    if (input.positionWS.y < -0.10)
                    {
                        half slopeAo = (half)(smoothstep(-0.10, -0.40, input.positionWS.y) * (1.0 - smoothstep(-0.44, -0.74, input.positionWS.y)));
                        albedo *= (1.0h - slopeAo * 0.14h);

                        half wetBand = (half)(smoothstep(-0.34, -0.66, input.positionWS.y) * (1.0 - smoothstep(-0.74, -0.96, input.positionWS.y)));
                        albedo *= (1.0h - wetBand * 0.24h);
                        localSpec = lerp(localSpec, 0.30h, wetBand);

                        half submerged = (half)smoothstep(-0.68, -0.98, input.positionWS.y);
                        riverSubmergedMask = submerged;
                        albedo = lerp(albedo, albedo * half3(0.92h, 1.05h, 1.07h) + half3(0.03h, 0.06h, 0.07h), submerged * 0.52h);
                    }
                }

                // STEP-06A.5: Per-fragment shadowCoord keeps champion & turret ground shadow edges crisp across large terrain triangles.
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);

                half rawNdl = saturate(dot(normal, light.direction));
                half shadowScale = (_MobaShadowIntensity > 0.001h) ? _MobaShadowIntensity : 1.0h;
                half castShadow = lerp(1.0h, light.shadowAttenuation, saturate(shadowScale));
                castShadow = lerp(castShadow, max(castShadow, 0.66h), riverSubmergedMask);

                half charMode = saturate(_IsCharacter);
                castShadow = lerp(castShadow, lerp(0.76h, 1.0h, castShadow), charMode);

                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half formShade = smoothstep(0.04h, 0.92h, rawNdl * 0.74h + 0.26h);
                half shadowFactor = lerp(1.0h - _ShadowDepth * 0.58h, 1.0h, castShadow);
                half combinedLit = formShade * shadowFactor;

                // STEP-06A.5: 3-Tone Hemisphere Fill (cool sky fill on shadow faces + balanced warm sunlit key + opposite rock relief bounce)
                half3 shadowTint = max(_ShadeColor.rgb * lerp(0.80h, 1.02h, castShadow), half3(0.22h, 0.32h, 0.47h));
                half3 direct = lerp(shadowTint, half3(1.04h, 0.99h, 0.92h), combinedLit) * light.color;

                half backFill = saturate(dot(normal, half3(0.55h, 0.38h, -0.74h)) * 0.5h + 0.5h);
                half3 coolBackTint = half3(0.08h, 0.14h, 0.22h) * (backFill * (1.0h - combinedLit * 0.65h));

                if (charMode > 0.5h)
                {
                    half camNdl = saturate(dot(normal, normalize(viewDirection + float3(0.0, 0.72, 0.0))));
                    direct += half3(0.14h, 0.15h, 0.17h) * smoothstep(0.28h, 0.95h, camNdl);
                    half groundBounce = saturate(-normal.y * 0.5h + 0.5h);
                    direct += half3(0.10h, 0.14h, 0.13h) * groundBounce;
                }

                // Smooth 3-tier trilight hemisphere ambient (ground -> equator -> sky) for sculptural cliff & masonry volume
                half ny = normal.y;
                half3 equatorAmbient = lerp(_MobaAmbientGround.rgb, _MobaAmbientSky.rgb, 0.46h) * half3(0.92h, 0.96h, 1.02h);
                half3 ambient = ny >= 0.0h
                    ? lerp(equatorAmbient, _MobaAmbientSky.rgb, ny)
                    : lerp(equatorAmbient, _MobaAmbientGround.rgb, -ny);
                ambient *= lerp(0.74h, 1.0h, castShadow);

                half3 color = albedo * (direct + ambient + coolBackTint);
                half3 slateFloor = half3(0.094h, 0.145h, 0.220h) * (0.42h + 0.58h * albedo);
                color = max(color, slateFloor);

                if (localSpec > 0.01h)
                {
                    float3 halfVec = normalize(light.direction + viewDirection);
                    half specPower = lerp(20.0h, 34.0h, saturate(localSpec * 1.4h));
                    half spec = min(0.54h, pow(saturate(dot(normal, halfVec)), specPower) * localSpec * rawNdl * castShadow);
                    color += light.color * spec * (0.42h + albedo * 0.52h);
                }

                half fresnel = 1.0h - saturate(dot(geomNormal, viewDirection));
                if (_RimStrength > 0.005h)
                {
                    half rimPow = pow(fresnel, lerp(3.0h, 3.5h, charMode));
                    half3 rimTint = lerp(lerp(light.color, _MobaAmbientSky.rgb * 1.55h, 0.42h), half3(0.486h, 0.784h, 1.0h), charMode);
                    half rim = rimPow * _RimStrength * lerp(0.28h + 0.60h * combinedLit, 1.15h, charMode);
                    color += rim * rimTint;
                }

                if (_OutlineGlow > 0.005h)
                {
                    half targetEdge = smoothstep(0.36h, 0.72h, fresnel) * saturate(_OutlineGlow);
                    color = lerp(color, _OutlineColor.rgb * 1.45h, targetEdge * 0.88h);
                }

                color += albedo * _Emission;

                half flashAmt = saturate(_Flash);
                if (flashAmt > 0.001h)
                {
                    half flashRim = pow(fresnel, 1.8h);
                    color += half3(1.0h, 0.965h, 0.878h) * flashAmt * (0.14h + 0.26h * flashRim);
                    color = min(color, half3(1.04h, 1.02h, 0.98h));
                }

                // STEP-06A.5: Soft Highlight Roll-off knee (> 0.82) prevents blown-out white glare on sunlit turret pedestals & bright stones
                half3 overBright = max(color - 0.82h, 0.0h);
                color = min(color, 0.82h) + overBright / (1.0h + overBright * 2.15h);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            ShadowVaryings VertShadow(ShadowAttributes input)
            {
                ShadowVaryings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = posCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 FragShadow(ShadowVaryings input) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                clip(alpha - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
