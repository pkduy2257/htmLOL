// Authentic Riot Summoner's Rift River Water shader for URP:
// Uses 100% native textures extracted directly from Map11.wad.client:
// - _WaterTex    (ASSETS/Maps/Particles/SR/Base_WaterTextureAdd.tex)
// - _CausticsTex (ASSETS/Shared/Particles/SRU_River_WaterCaustics_01.tex)
// - _RippleTex   (ASSETS/Shared/Particles/SRU_River_Ripples_01.tex)
// - _FoamTex     (ASSETS/Shared/Particles/SRU_River_LongWhiteWavyFoam_01.tex)
// Preserves Riot's hand-painted riverbed stones underneath with clean translucent depth, flowing currents,
// natural shoreline foam, soft directional sun highlights, and subtle footstep wake ripples. Zero procedural blobs!
Shader "Moba/RiftRiver"
{
    Properties
    {
        _WaterTex("Riot Base Water", 2D) = "black" {}
        _CausticsTex("Riot River Caustics", 2D) = "black" {}
        _RippleTex("Riot River Ripples", 2D) = "black" {}
        _FoamTex("Riot River Foam", 2D) = "black" {}
        _ShallowColor("Màu nước nông ven bờ", Color) = (0.227, 0.431, 0.451, 0.16)
        _DeepColor("Màu nước sâu lòng sông", Color) = (0.133, 0.314, 0.333, 0.50)
        _FlowSpeed("Tốc độ dòng chảy", Float) = 0.055
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "RiverAuthentic"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_WaterTex);    SAMPLER(sampler_WaterTex);
            TEXTURE2D(_CausticsTex); SAMPLER(sampler_CausticsTex);
            TEXTURE2D(_RippleTex);   SAMPLER(sampler_RippleTex);
            TEXTURE2D(_FoamTex);     SAMPLER(sampler_FoamTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _FlowSpeed;
            CBUFFER_END

            half4 _MobaAmbientSky;
            float4 _MobaBushActors[12];
            int _MobaBushActorCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR; // r = normalized riverbed depth, g = topological open-edge feather softness
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half2 depthAndEdge : TEXCOORD1; // x = depth, y = edgeSoft
                half fogFactor : TEXCOORD2;
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD3;
                #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionWS = posInputs.positionWS;
                output.positionCS = posInputs.positionCS;
                output.depthAndEdge = half2(input.color.r, input.color.g);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                output.shadowCoord = GetShadowCoord(posInputs);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 wp = input.positionWS.xz;
                // Align river UVs directly along Summoner's Rift diagonal river stream (Baron -> Mid -> Dragon)
                float streamU = (-wp.x + wp.y) * 0.70710678; // along river flow
                float streamV = (wp.x + wp.y) * 0.70710678;  // across river width
                float t = _Time.y * _FlowSpeed;

                // Dual counter-phased UV scrolling of authentic Riot water & caustics textures
                float2 uvWaterA = float2(streamV * 0.085, streamU * 0.075 - t * 1.15);
                float2 uvWaterB = float2(streamV * 0.115 + 0.37, streamU * 0.095 - t * 0.78);
                half3 waterA = SAMPLE_TEXTURE2D(_WaterTex, sampler_WaterTex, uvWaterA).rgb;
                half3 waterB = SAMPLE_TEXTURE2D(_WaterTex, sampler_WaterTex, uvWaterB).rgb;
                half waterFlow = saturate((waterA.r + waterB.g) * 0.45h);

                float2 uvCausticA = float2(streamV * 0.11 + waterA.r * 0.04, streamU * 0.11 - t * 0.85);
                float2 uvCausticB = float2(streamV * 0.14 - waterB.g * 0.04 + 0.5, streamU * 0.13 - t * 0.52);
                half causticA = SAMPLE_TEXTURE2D(_CausticsTex, sampler_CausticsTex, uvCausticA).r;
                half causticB = SAMPLE_TEXTURE2D(_CausticsTex, sampler_CausticsTex, uvCausticB).r;
                // Luminous shallow-water animated caustics (#6EC6CA) using Riot's native SRU_River_WaterCaustics_01 texture
                half caustics = saturate(max(causticA * causticB * 2.2h, (causticA + causticB) * 0.36h));

                float2 uvRipple = float2(streamV * 0.14, streamU * 0.09 - t * 1.35);
                half ripple = SAMPLE_TEXTURE2D(_RippleTex, sampler_RippleTex, uvRipple).r;

                // Authentic Riot wavy shoreline foam hugging recessed stone banks & bridge abutments
                float2 uvFoam = float2(streamU * 0.14 - t * 0.90, streamV * 0.16);
                half foamTex = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, uvFoam).r;

                half depth = saturate(input.depthAndEdge.x);
                half edgeSoft = saturate(input.depthAndEdge.y);
                // Zero-DepthTexture shoreline & mouth feathering [STEP-05]:
                // Combines expanded riverbed depth ramp + topological open-edge softness + subtle organic flow perturbation
                half shoreNoise = (waterA.r - 0.5h) * 0.14h + (waterB.g - 0.5h) * 0.08h;
                half depthFade = smoothstep(0.0h, 0.48h, depth + shoreNoise * 0.22h);
                half boundaryFade = smoothstep(0.0h, 0.72h, edgeSoft + shoreNoise * 0.26h);
                half edgeFade = depthFade * boundaryFade;
                half depthCurve = smoothstep(0.12h, 0.88h, depth);
                half4 baseWater = lerp(_ShallowColor, _DeepColor, depthCurve);

                // Recessed soft shoreline foam modulated by boundaryFade so open polygon borders never glow or hard-cut
                half shoreBand = (1.0h - smoothstep(0.10h, 0.44h, depth)) * smoothstep(0.04h, 0.20h, depth);
                half shoreFoam = saturate(shoreBand * (0.14h + foamTex * 0.46h)) * boundaryFade;

                // Subtle concentric footstep wake rings when champions or minions wade near water
                half actorWake = 0.0h;
                int actorCount = min(_MobaBushActorCount, 12);
                for (int i = 0; i < actorCount; i++)
                {
                    float4 actor = _MobaBushActors[i];
                    if (actor.w > 0.01)
                    {
                        float2 dVec = wp - actor.xz;
                        float d2 = dot(dVec, dVec);
                        if (d2 < 9.0)
                        {
                            float d = sqrt(d2);
                            float atten = 1.0 - (d * 0.33333334);
                            float ring = sin(d * 9.0 - _Time.y * 5.6) * 0.5 + 0.5;
                            actorWake = max(actorWake, (half)(smoothstep(0.68, 0.96, ring) * atten * atten));
                        }
                    }
                }

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #else
                    float4 shadowCoord = float4(0, 0, 0, 0);
                #endif
                Light mainLight = GetMainLight(shadowCoord);
                half shadow = lerp(0.78h, 1.0h, mainLight.shadowAttenuation);

                // Subtle sky Fresnel reflection & gentle ripple normal (Strength = 0.18)
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 waterNormal = normalize(float3((waterA.r - waterB.r) * 0.18, 1.0, (ripple - 0.5) * 0.18));
                half fresnel = pow(1.0h - saturate(dot(waterNormal, viewDir)), 3.6h);

                // Translucent shallow river composite: #3A6E73 -> #225055 + #7BD3D8 caustics (alpha 0.18) revealing riverbed stones beneath
                half shallowFactor = 1.0h - depthCurve * 0.35h;
                half3 color = baseWater.rgb * (0.88h + 0.22h * shadow);
                color += half3(0.482h, 0.827h, 0.847h) * (caustics * 0.26h * shallowFactor + waterFlow * 0.10h + ripple * 0.08h) * shadow;
                color = lerp(color, _MobaAmbientSky.rgb * 1.12h, fresnel * 0.20h);
                color = lerp(color, half3(0.76h, 0.88h, 0.90h) * (0.82h + 0.18h * shadow), saturate(shoreFoam * 0.24h + actorWake * 0.36h));

                // Translucent shallow river alpha (0.16 edge -> 0.50 center max) melting seamlessly to 0.00 at every bank & mouth
                half alpha = saturate(baseWater.a * edgeFade + caustics * 0.14h * edgeFade * shallowFactor + shoreFoam * 0.10h + actorWake * 0.16h * edgeFade);
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
