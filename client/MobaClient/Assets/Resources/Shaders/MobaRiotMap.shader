// Authentic Summoner's Rift Map11 Hand-Painted Terrain & Architecture Shader [STEP-06D]
// - Preserves Riot's native sRGB -> Linear baked diffuse textures (base_srx.mapgeo v18 BAKED_DIFFUSE_TEXTURE)
// - Pure hand-painted matte shading driven by MapSunProperties (sunDirection, lightMapColorScale)
// - Smooth circular Fog of War transition (_MobaFowSources[16]) matching Summoner's Rift soft twilight edge
// - Includes DepthOnly pass so URP _CameraDepthTexture works accurately for Soft Particles
Shader "Moba/RiotMap"
{
    Properties
    {
        [MainTexture] _BaseMap("Map11 Diffuse", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.0
        _ShadeColor("Shadow Tint", Color) = (0.30, 0.39, 0.52, 1)
        _ShadowDepth("Shadow Depth", Range(0.0, 1.0)) = 0.42
        _RiverBedEnhance("Riverbed Enhance", Float) = 0
        _VertexColorWeight("Vertex Color Weight", Float) = 0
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
            half _RiverBedEnhance;
            half _VertexColorWeight;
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
            half _MobaShadowIntensity;
            float4 _MobaFowSources[16];
            int _MobaFowSourceCount;
            float _MobaFowEnabled;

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
                float4 shadowCoord : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.shadowCoord = GetShadowCoord(pos);
                return output;
            }

            half ComputeSoftFowVisibility(float3 posWS)
            {
                if (_MobaFowEnabled < 0.5 || _MobaFowSourceCount <= 0)
                {
                    return 1.0h;
                }
                float vis = 0.0;
                int count = min(_MobaFowSourceCount, 16);
                for (int i = 0; i < count; i++)
                {
                    float4 src = _MobaFowSources[i];
                    float rad = max(src.w, 0.5);
                    float rOut = rad + 1.2;
                    float2 delta = posWS.xz - src.xz;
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
                        return 1.0h;
                    }
                    float edge = 1.0 - smoothstep(rInSq, rOutSq, d2);
                    vis = max(vis, edge);
                }
                return (half)saturate(vis);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);

                half3 albedo = _BaseColor.rgb * texColor.rgb * lerp(half3(1, 1, 1), input.color.rgb, _VertexColorWeight);
                float3 normal = normalize(input.normalWS);

                half riverSubmergedMask = 0.0h;
                if (_RiverBedEnhance > 0.5h && input.positionWS.y < -0.10)
                {
                    half slopeAo = (half)(smoothstep(-0.10, -0.40, input.positionWS.y) * (1.0 - smoothstep(-0.44, -0.74, input.positionWS.y)));
                    albedo *= (1.0h - slopeAo * 0.12h);

                    half wetBand = (half)(smoothstep(-0.34, -0.66, input.positionWS.y) * (1.0 - smoothstep(-0.74, -0.96, input.positionWS.y)));
                    albedo *= (1.0h - wetBand * 0.22h);

                    half submerged = (half)smoothstep(-0.68, -0.98, input.positionWS.y);
                    riverSubmergedMask = submerged;
                    albedo = lerp(albedo, albedo * half3(0.92h, 1.04h, 1.06h) + half3(0.02h, 0.04h, 0.05h), submerged * 0.45h);
                }

                Light light = GetMainLight(input.shadowCoord);

                half rawNdl = saturate(dot(normal, light.direction));
                half shadowScale = (_MobaShadowIntensity > 0.001h) ? _MobaShadowIntensity : 0.72h;
                half castShadow = lerp(1.0h, light.shadowAttenuation, saturate(shadowScale));
                castShadow = lerp(castShadow, max(castShadow, 0.68h), riverSubmergedMask);

                half formShade = lerp(0.76h, 1.12h, smoothstep(0.05h, 0.88h, rawNdl * 0.65h + 0.35h));
                half shadowFactor = lerp(1.0h - _ShadowDepth * 0.48h, 1.0h, castShadow);
                half3 shadowTint = lerp(_ShadeColor.rgb, half3(1.0h, 0.99h, 0.96h), shadowFactor);
                half3 lit = albedo * (formShade * shadowTint * light.color * 0.84h + lerp(_MobaAmbientGround.rgb, _MobaAmbientSky.rgb, normal.y * 0.5h + 0.5h) * 0.48h);

                half fowVis = ComputeSoftFowVisibility(input.positionWS);
                half3 fowTint = lerp(half3(0.38h, 0.46h, 0.58h), half3(1.0h, 1.0h, 1.0h), fowVis);
                lit *= fowTint;

                lit = MixFog(lit, input.fogFactor);
                return half4(lit, 1.0h);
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
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
