// Max-Setting hand-painted League of Legends 3-Pass Forward Pipeline shader for URP:
// - Pass 1 (UniversalForward): Anti-aliased micro-relief, biological stone moss (_MossStrength), wet riverbed caustics,
//   and dedicated League Character Shading (_IsCharacter: camera-aligned MatCap/Rim + protected readability in shadows)
// - Pass 2 (SRPDefaultUnlit): Lightweight Inverted-Hull hand-painted Inking Outline (_InkWidth) for champions & minions
// - Pass 3 (UniversalForwardOnly): Team-colored X-Ray Silhouette (ZTest Greater) when champions walk behind turrets/walls
Shader "Moba/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Màu", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.4
        _VertexColorWeight("Dùng màu đỉnh", Float) = 0
        _Emission("Tự phát sáng", Float) = 0
        _Flash("Lóe trắng", Float) = 0
        _ShadeColor("Màu vùng tối", Color) = (0.34, 0.42, 0.56, 1)
        _ShadowDepth("Độ sâu bóng đổ", Range(0.0, 1.0)) = 0.52
        _DetailBump("Độ nổi khối chi tiết", Range(0.0, 1.5)) = 0.42
        _CavityStrength("Độ sâu khe rãnh", Range(0.0, 1.0)) = 0.24
        _RimStrength("Độ viền sáng", Float) = 0.26
        _SpecularStrength("Độ bóng kim loại", Range(0.0, 1.0)) = 0.24
        _OutlineColor("Màu viền mục tiêu", Color) = (1.0, 0.14, 0.10, 1)
        _OutlineGlow("Cường độ viền mục tiêu", Float) = 0
        _MossStrength("Độ phủ rêu đá sinh học", Range(0.0, 1.0)) = 0
        _RiverBedEnhance("Hiệu ứng đáy sông ẩm ướt", Float) = 0
        _IsCharacter("Chế độ ánh sáng tướng LMHT", Float) = 0
        _InkWidth("Độ dày viền mực Inverted Hull", Range(0.0, 0.05)) = 0
        _InkColor("Màu viền mực", Color) = (0.05, 0.08, 0.12, 1)
        _XRayColor("Màu bóng mờ X-Ray sau vật cản", Color) = (0.18, 0.68, 1.0, 1)
        _XRayAlpha("Độ rõ bóng mờ X-Ray", Range(0.0, 1.0)) = 0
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
            half _InkWidth;
            half4 _InkColor;
            half4 _XRayColor;
            half _XRayAlpha;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Stencil
            {
                Ref [_StencilRef]
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _MOBA_MICRO_RELIEF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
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

            float OrganicField(float2 p)
            {
                float a = sin(p.x * 0.42 + cos(p.y * 0.37) * 1.4);
                float b = cos(p.y * 0.51 - sin(p.x * 0.33) * 1.2);
                float c = sin((p.x + p.y) * 0.27 + 1.1);
                return saturate((a * 0.42 + b * 0.38 + c * 0.20) * 0.5 + 0.5);
            }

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
                clip(texColor.a - _Cutoff);
                half3 albedo = _BaseColor.rgb * texColor.rgb * lerp(half3(1, 1, 1), input.color.rgb, _VertexColorWeight);

                float3 geomNormal = normalize(input.normalWS);
                half lum = dot(texColor.rgb, half3(0.299h, 0.587h, 0.114h));
                half localSpec = _SpecularStrength;

                #if defined(_MOBA_MICRO_RELIEF)
                // Smoothly filtered screen-space micro-relief bump mapping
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

                // Physically grounded Summoner's Rift biological stone moss
                if (_MossStrength > 0.001h)
                {
                    float2 wp = input.positionWS.xz;
                    float2 rel = wp - float2(29.5355, 20.5178);
                    float along = (rel.x + rel.y) * 0.70710678;
                    float midSide = abs((-rel.x + rel.y) * 0.70710678);

                    float dryMidCenter = 1.0 - smoothstep(2.9, 5.1, midSide);
                    float dryBlueBase = 1.0 - smoothstep(20.0, 32.0, along);
                    float dryRedBase = smoothstep(112.0, 124.0, along);
                    float dryTopLane = (1.0 - smoothstep(16.0, 21.5, wp.x)) * smoothstep(46.0, 56.0, wp.y) * (1.0 - smoothstep(126.0, 134.0, wp.y))
                                     + (1.0 - smoothstep(125.0, 131.0, wp.y)) * smoothstep(24.0, 36.0, wp.x) * (1.0 - smoothstep(104.0, 114.0, wp.x));
                    float dryBotLane = (1.0 - smoothstep(10.0, 15.5, wp.y)) * smoothstep(52.0, 62.0, wp.x) * (1.0 - smoothstep(134.0, 142.0, wp.x))
                                     + (1.0 - smoothstep(135.0, 141.0, wp.x)) * smoothstep(22.0, 32.0, wp.y) * (1.0 - smoothstep(94.0, 104.0, wp.y));

                    float dryZone = saturate(max(max(dryMidCenter, max(dryBlueBase, dryRedBase) * 0.78), saturate(dryTopLane + dryBotLane) * 0.82));
                    float elevatedRock = smoothstep(0.45, 1.35, input.positionWS.y);
                    float riverDamp = smoothstep(-0.02, -0.42, input.positionWS.y) * (1.0 - smoothstep(-0.75, -1.05, input.positionWS.y));
                    float moisture = saturate((1.0 - dryZone) * 0.88 + elevatedRock * 0.92 + riverDamp * 0.85);

                    float upCatch = smoothstep(0.28, 0.76, geomNormal.y);
                    float organicA = OrganicField(wp * 0.95);
                    float organicB = OrganicField(wp * 2.35 + float2(7.4, -3.9));
                    float patchShape = smoothstep(0.34, 0.76, organicA * 0.68 + organicB * 0.32);

                    half chroma = max(albedo.r, max(albedo.g, albedo.b)) - min(albedo.r, min(albedo.g, albedo.b));
                    half stoneMask = 1.0h - smoothstep(0.22h, 0.42h, chroma);

                    half mossMask = saturate((half)(upCatch * moisture * patchShape) * stoneMask * _MossStrength);
                    half3 mossDeep = half3(0.14h, 0.25h, 0.13h);
                    half3 mossFresh = half3(0.26h, 0.38h, 0.16h);
                    half3 mossColor = lerp(mossDeep, mossFresh, (half)organicB) * lerp(0.76h, 1.12h, lum);

                    half dampRing = saturate((half)(moisture * smoothstep(0.22, 0.50, organicA)) * (1.0h - mossMask) * 0.22h * _MossStrength);
                    albedo *= (1.0h - dampRing);
                    albedo = lerp(albedo, mossColor, mossMask * 0.68h);
                    localSpec = lerp(localSpec, 0.04h, mossMask);
                }
                #else
                float3 normal = geomNormal;
                half cavity = lerp(1.0h - _CavityStrength * 0.18h, 1.02h, smoothstep(0.10h, 0.60h, lum));
                albedo *= cavity;
                #endif

                // Wet sunlit riverbed below water line (neutral readable stone brightness, never pitch-black!)
                // + subtle 12% moss-green desaturation on map grass (Riot 4-tier visual hierarchy)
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
                        // 3-Tier Shallow River Entrance Depth Transition [ENV-01]:
                        // Tier 1 (y in [-0.10, -0.52]): soft slope crevice AO descending from Mid Lane into river mouth
                        half slopeAo = (half)(smoothstep(-0.10, -0.44, input.positionWS.y) * (1.0 - smoothstep(-0.46, -0.70, input.positionWS.y)));
                        albedo *= (1.0h - slopeAo * 0.14h);

                        // Tier 2 (y in [-0.46, -0.78]): damp darkened wet soil shoreline band (-28% albedo, glossy wet sheen)
                        half wetBand = (half)(smoothstep(-0.44, -0.68, input.positionWS.y) * (1.0 - smoothstep(-0.74, -0.92, input.positionWS.y)));
                        albedo *= (1.0h - wetBand * 0.26h);
                        localSpec = lerp(localSpec, 0.34h, wetBand);

                        // Tier 3 (y < -0.70): sunlit neutral riverbed pebbles clearly visible through translucent shallow water
                        half submerged = (half)smoothstep(-0.70, -0.98, input.positionWS.y);
                        riverSubmergedMask = submerged;
                        albedo = lerp(albedo, albedo * half3(0.92h, 1.05h, 1.07h) + half3(0.03h, 0.06h, 0.07h), submerged * 0.52h);
                    }
                }

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);

                half rawNdl = saturate(dot(normal, light.direction));
                half shadowScale = (_MobaShadowIntensity > 0.001h) ? _MobaShadowIntensity : 1.0h;
                half castShadow = lerp(1.0h, light.shadowAttenuation, saturate(shadowScale));
                // Protect recessed riverbed pebbles from deep cliff cast shadows so underwater stones stay clearly visible
                castShadow = lerp(castShadow, max(castShadow, 0.66h), riverSubmergedMask);

                // Authentic League Character Shader rule:
                // Champions & minions resist harsh structure cast shadows while terrain & walls keep deep 3D shadow contrast!
                half charMode = saturate(_IsCharacter);
                castShadow = lerp(castShadow, lerp(0.76h, 1.0h, castShadow), charMode);

                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // Sculpted 3D form shading: warm sunlit faces vs cool slate-blue shadows (#182538 - #22354D, never pitch-black #000000!)
                half formShade = smoothstep(0.04h, 0.92h, rawNdl * 0.74h + 0.26h);
                half shadowFactor = lerp(1.0h - _ShadowDepth * 0.56h, 1.0h, castShadow);
                half combinedLit = formShade * shadowFactor;

                // STEP-06A.5: 3-Tone Hemisphere Fill + soft Highlight Roll-off matching MobaToonEnv (100% SRP Batcher compatible)
                half3 shadowTint = max(_ShadeColor.rgb * lerp(0.82h, 1.02h, castShadow), half3(0.22h, 0.32h, 0.47h));
                half3 direct = lerp(shadowTint, half3(1.06h, 1.01h, 0.94h), combinedLit) * light.color;
                half backFill = saturate(dot(normal, half3(0.55h, 0.38h, -0.74h)) * 0.5h + 0.5h);
                half3 coolBackTint = half3(0.08h, 0.14h, 0.22h) * (backFill * (1.0h - combinedLit * 0.60h));

                // Camera-aligned stylized MatCap key + soft Hemisphere Ground Bounce for champions & minions
                if (charMode > 0.5h)
                {
                    half camNdl = saturate(dot(normal, normalize(viewDirection + float3(0.0, 0.72, 0.0))));
                    direct += half3(0.14h, 0.15h, 0.17h) * smoothstep(0.28h, 0.95h, camNdl);
                    half groundBounce = saturate(-normal.y * 0.5h + 0.5h);
                    direct += half3(0.10h, 0.14h, 0.13h) * groundBounce;
                }

                half ny = normal.y;
                half3 equatorAmbient = lerp(_MobaAmbientGround.rgb, _MobaAmbientSky.rgb, 0.46h) * half3(0.92h, 0.96h, 1.02h);
                half3 ambient = ny >= 0.0h
                    ? lerp(equatorAmbient, _MobaAmbientSky.rgb, ny)
                    : lerp(equatorAmbient, _MobaAmbientGround.rgb, -ny);
                ambient *= lerp(0.74h, 1.0h, castShadow);
                half3 color = albedo * (direct + ambient + coolBackTint);
                // Pitch-black shadow elimination floor: lift darkest rock/tree-base/pedestal crevices to deep slate blue (#182538)
                half3 slateFloor = half3(0.094h, 0.145h, 0.220h) * (0.42h + 0.58h * albedo);
                color = max(color, slateFloor);

                float3 halfVec = normalize(light.direction + viewDirection);
                half specPower = lerp(20.0h, 34.0h, saturate(localSpec * 1.4h));
                half spec = min(0.72h, pow(saturate(dot(normal, halfVec)), specPower) * localSpec * rawNdl * castShadow);
                color += light.color * spec * (0.45h + albedo * 0.55h);

                // Authentic League Fresnel Rim Light separating champions from terrain:
                // Bright sky-blue rim #7CC8FF with (1 - N.V)^3.5 falloff on characters
                half fresnel = 1.0h - saturate(dot(geomNormal, viewDirection));
                half rimPow = pow(fresnel, lerp(3.0h, 3.5h, charMode));
                half3 rimTint = lerp(lerp(light.color, _MobaAmbientSky.rgb * 1.65h, 0.42h), half3(0.486h, 0.784h, 1.0h), charMode);
                half rim = rimPow * _RimStrength * lerp(0.28h + 0.64h * combinedLit, 1.15h, charMode);
                color += rim * rimTint;

                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, input.positionWS);
                    half addNdl = saturate(dot(normal, addLight.direction) * 0.72h + 0.28h);
                    color += albedo * addLight.color * (addLight.distanceAttenuation * addNdl * 0.72h);
                }
                #endif

                half targetEdge = smoothstep(0.36h, 0.72h, fresnel) * saturate(_OutlineGlow);
                color = lerp(color, _OutlineColor.rgb * 1.45h, targetEdge * 0.88h);

                color += albedo * _Emission;
                // Controlled warm rim-biased Hit Flash (#FFF6E0): adds subtle warm rim highlight without ever white-washing or triggering Bloom!
                half flashAmt = saturate(_Flash);
                if (flashAmt > 0.001h)
                {
                    half flashRim = pow(fresnel, 1.8h);
                    color += half3(1.0h, 0.965h, 0.878h) * flashAmt * (0.14h + 0.26h * flashRim);
                    color = min(color, half3(1.04h, 1.02h, 0.98h));
                }
                // STEP-06A.5: Soft Highlight Roll-off knee (> 0.86) preserves champion pop while preventing clipped glare
                half3 overBright = max(color - 0.86h, 0.0h);
                color = min(color, 0.86h) + overBright / (1.0h + overBright * 1.75h);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // Pass 2: Lightweight Inverted-Hull Hand-Painted Inking Outline (only extruded when _InkWidth > 0)
        Pass
        {
            Name "InkingOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex VertInk
            #pragma fragment FragInk
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half fogFactor : TEXCOORD0;
            };

            Varyings VertInk(Attributes input)
            {
                Varyings output;
                if (_InkWidth <= 0.0005h)
                {
                    // Degenerate off-clip triangle: zero fragment cost for terrain & structures
                    output.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                    output.fogFactor = 0.0h;
                    return output;
                }
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float camDist = distance(_WorldSpaceCameraPos, posWS);
                // Keep ink stroke crisp at both close-up zoom (8m) and standard gameplay distance (21m)
                float distScale = clamp(camDist / 18.0, 0.55, 1.35);
                posWS += normWS * ((float)_InkWidth * distScale);
                output.positionCS = TransformWorldToHClip(posWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 FragInk(Varyings input) : SV_Target
            {
                half3 col = MixFog(_InkColor.rgb, input.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // Pass 3: Team-colored X-Ray Silhouette when champions walk behind turrets, inhibitors, or tall walls.
        // Stencil Ref 2 Comp NotEqual prevents self-occlusion so X-Ray ONLY renders behind external occluders!
        Pass
        {
            Name "XRaySilhouette"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZTest Greater
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil
            {
                Ref 2
                Comp NotEqual
            }

            HLSLPROGRAM
            #pragma vertex VertXRay
            #pragma fragment FragXRay

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings VertXRay(Attributes input)
            {
                Varyings output;
                if (_XRayAlpha <= 0.01h)
                {
                    output.positionCS = float4(0.0, 0.0, -2.0, 1.0);
                    output.positionWS = float3(0, 0, 0);
                    output.normalWS = float3(0, 1, 0);
                    return output;
                }
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 FragXRay(Varyings input) : SV_Target
            {
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = 1.0h - saturate(dot(normalize(input.normalWS), viewDir));
                half edge = smoothstep(0.15h, 0.82h, fresnel);
                half3 col = lerp(_XRayColor.rgb * 0.72h, _XRayColor.rgb * 1.45h, edge);
                half alpha = _XRayAlpha * lerp(0.32h, 0.92h, edge);
                return half4(col, alpha);
            }
            ENDHLSL
        }

        // Custom Alpha-Clipped ShadowCaster Pass: prevents alpha-card foliage/decal quads from casting opaque black squares!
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
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
