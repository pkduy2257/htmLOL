// Authentic Riot Summoner's Rift interactive 3D brush shader (m115 / VertexDeform_inst) for URP (Refined v2):
// - Matches exact deep-olive hand-painted Riot river & jungle reed palette
// - Physical parting/bending deformation when champions, minions, clones, or Wards sit inside (_MobaBushActors)
// - Natural warm vision illumination when own champion/allies enter + subtle crisp Hextech teal sheen when warded
Shader "Moba/RiftBush"
{
    Properties
    {
        [MainTexture] _BaseMap("Bush Texture", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (0.50, 0.60, 0.43, 1)
        _ShadeColor("Shadow Tint", Color) = (0.22, 0.32, 0.34, 1)
        _RootColor("Brush Root Moss", Color) = (0.110, 0.192, 0.129, 1)
        _MidColor("Brush Mid Moss", Color) = (0.196, 0.306, 0.169, 1)
        _TipColor("Brush Tip Moss", Color) = (0.306, 0.420, 0.220, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.22
        _OpaqueMode("Hand-Painted Chunky Mode", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _RootColor;
                half4 _MidColor;
                half4 _TipColor;
                half _Cutoff;
                half _OpaqueMode;
            CBUFFER_END

            half4 _MobaAmbientSky;
            half4 _MobaAmbientGround;

            float4 _MobaBushActors[12];
            int _MobaBushActorCount;

            float4 _MobaBushVision[12];
            int _MobaBushVisionCount;

            float4 _MobaFowSources[16];
            int _MobaFowSourceCount;
            float _MobaFowEnabled;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                half3 interactData : TEXCOORD3; // x = bendAmount, y = visionReveal, z = wardReveal
                float4 shadowCoord : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);

                float tipMask = saturate((input.uv.y - 0.08) * 1.15);
                float bendMask = tipMask * tipMask;

                float windPhase = _Time.y * 1.60 + posWS.x * 0.38 + posWS.z * 0.31;
                float swayX = sin(windPhase) * 0.055 * tipMask;
                float swayZ = cos(windPhase * 0.82 + 0.7) * 0.040 * tipMask;

                float2 pushXZ = float2(0.0, 0.0);
                float maxPush = 0.0;
                int actorCount = min(_MobaBushActorCount, 12);
                for (int i = 0; i < actorCount; i++)
                {
                    float4 actor = _MobaBushActors[i];
                    float radius = max(actor.w, 0.001);
                    float2 delta = posWS.xz - actor.xz;
                    float dist = length(delta);
                    if (dist < radius)
                    {
                        float t = 1.0 - (dist / radius);
                        float smoothT = t * t * (3.0 - 2.0 * t);
                        float2 dir = dist > 0.04
                            ? (delta / dist)
                            : normalize(float2(sin(posWS.x * 19.3 + posWS.z * 7.1), cos(posWS.z * 17.7 - posWS.x * 11.3)) + float2(0.001, 0.0));
                        float rustle = 1.0 + sin(_Time.y * 13.0 + posWS.x * 4.2 + posWS.z * 3.7) * 0.12 * smoothT;
                        pushXZ += dir * (smoothT * 1.12 * rustle);
                        maxPush = max(maxPush, smoothT);
                    }
                }

                float visionMask = 0.0;
                float wardMask = 0.0;
                int visionCount = min(_MobaBushVisionCount, 12);
                for (int v = 0; v < visionCount; v++)
                {
                    float4 src = _MobaBushVision[v];
                    float rad = abs(src.w);
                    if (rad > 0.01)
                    {
                        float d = length(posWS.xz - src.xz);
                        if (d < rad)
                        {
                            float vt = 1.0 - (d / rad);
                            float smoothV = smoothstep(0.0, 1.0, vt);
                            visionMask = max(visionMask, smoothV);
                            if (src.w < 0.0)
                            {
                                wardMask = max(wardMask, smoothV);
                            }
                        }
                    }
                }

                posWS.x += swayX + pushXZ.x * bendMask;
                posWS.z += swayZ + pushXZ.y * bendMask;
                // Gentle arc droop under wind sway + actor parting keeps silhouettes organic at 56 deg camera pitch
                float windArcDroop = (abs(swayX) + abs(swayZ)) * 0.16;
                posWS.y -= (maxPush * 0.45 + visionMask * 0.10 + windArcDroop) * bendMask;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.interactData = half3((half)maxPush, (half)visionMask, (half)wardMask);
                output.shadowCoord = TransformWorldToShadowCoord(posWS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half v = saturate(input.uv.y);
                half3 albedo;
                if (_OpaqueMode > 0.5h)
                {
                    // Hand-Painted Chunky Stylized Brush [STEP-05]: muted Summoner's Rift moss palette driven by UnityPerMaterial CBUFFER
                    half3 baseCol = _RootColor.rgb;
                    half3 midCol = _MidColor.rgb;
                    half3 tipCol = _TipColor.rgb;
                    half edgeSoft = 0.84h + 0.16h * sin(saturate(input.uv.x) * 3.14159h);
                    half rootAo = lerp(0.74h, 1.0h, smoothstep(0.0h, 0.36h, v));
                    half3 grad = v < 0.52h ? lerp(baseCol, midCol, v / 0.52h) : lerp(midCol, tipCol, (v - 0.52h) / 0.48h);
                    albedo = grad * edgeSoft * rootAo;
                }
                else
                {
                    half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                    clip(texColor.a - _Cutoff);
                    half3 rootTint = half3(0.32h, 0.42h, 0.34h);
                    half3 midTint = half3(0.76h, 0.86h, 0.68h);
                    half3 tipTint = half3(0.96h, 1.02h, 0.78h);
                    half3 gradTint = v < 0.5h ? lerp(rootTint, midTint, v * 2.0h) : lerp(midTint, tipTint, (v - 0.5h) * 2.0h);
                    albedo = texColor.rgb * _BaseColor.rgb * gradTint;
                }

                Light mainLight = GetMainLight(input.shadowCoord);
                half shadowAtten = mainLight.shadowAttenuation;
                // Soft Half-Lambert diffuse (zero harsh specular sparkle or sub-pixel noise)
                half lit = lerp(0.54h, 1.0h, shadowAtten) * (0.76h + 0.24h * v);
                half3 direct = lerp(_ShadeColor.rgb * 0.86h, half3(0.98h, 0.96h, 0.88h), lit) * mainLight.color;

                half bendAmount = input.interactData.x;
                half visionReveal = input.interactData.y;
                half wardReveal = input.interactData.z;
                half3 backlit = half3(0.025h, 0.048h, 0.018h) * (v * shadowAtten + bendAmount * 0.20h);

                half3 ambient = lerp(_MobaAmbientGround.rgb, _MobaAmbientSky.rgb, 0.52h) * lerp(0.80h, 1.0h, shadowAtten);
                half3 color = albedo * (direct + ambient + backlit);

                // Tasteful vision reveal inside brush: crisp sunlit clarity when champion/ally enters, refined cyan-jade glow when warded
                half revealLift = 1.0h + visionReveal * 0.24h + bendAmount * 0.10h;
                color *= revealLift;
                color += half3(0.04h, 0.12h, 0.15h) * (wardReveal * (0.35h + 0.65h * v));
                color += half3(0.05h, 0.09h, 0.03h) * (visionReveal * (1.0h - wardReveal) * v);

                // Soft Fog of War dimming matching MobaRiotMap.shader (0-sqrt squared distance + early-out)
                if (_MobaFowEnabled > 0.5 && _MobaFowSourceCount > 0)
                {
                    float vis = 0.0;
                    int count = min(_MobaFowSourceCount, 16);
                    for (int fi = 0; fi < count; fi++)
                    {
                        float4 src = _MobaFowSources[fi];
                        float rad = max(src.w, 0.5);
                        float rOut = rad + 1.2;
                        float2 delta = input.positionWS.xz - src.xz;
                        float d2 = dot(delta, delta);
                        float rOutSq = rOut * rOut;
                        if (d2 >= rOutSq)
                        {
                            continue;
                        }
                        float rIn = max(rad - 3.6, 0.0);
                        float rInSq = rIn * rIn;
                        if (d2 <= rInSq)
                        {
                            vis = 1.0;
                            break;
                        }
                        vis = max(vis, 1.0 - smoothstep(rInSq, rOutSq, d2));
                    }
                    half fowVis = max((half)saturate(vis), visionReveal);
                    color *= lerp(half3(0.38h, 0.46h, 0.58h), half3(1.0h, 1.0h, 1.0h), fowVis);
                }

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Off
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _ShadeColor;
                half4 _RootColor;
                half4 _MidColor;
                half4 _TipColor;
                half _Cutoff;
                half _OpaqueMode;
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

            Varyings DepthVert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 DepthFrag(Varyings input) : SV_Target
            {
                if (_OpaqueMode <= 0.5h)
                {
                    half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a;
                    clip(alpha - _Cutoff);
                }
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
