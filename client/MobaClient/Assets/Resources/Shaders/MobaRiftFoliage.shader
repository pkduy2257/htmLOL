// Smooth hand-painted Summoner's Rift wild ecology shader for URP (Refined v2):
// Grounded muted woodland colors matching Riot's Map11 painted ground — zero neon pop, zero grain
Shader "Moba/RiftFoliage"
{
    Properties
    {
        _WindStrength("Độ đung đưa gió", Float) = 0.042
        _ShadeColor("Màu vùng tối", Color) = (0.18, 0.27, 0.30, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "FoliageLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _WindStrength;
                half4 _ShadeColor;
            CBUFFER_END

            half4 _MobaAmbientSky;
            half4 _MobaAmbientGround;
            float4 _MobaBushActors[12];
            int _MobaBushActorCount;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half tip : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float tipMask = saturate(input.uv.y);
                float bendMask = tipMask * tipMask;

                float phase = _Time.y * 1.75 + posWS.x * 0.52 + posWS.z * 0.44;
                posWS.x += sin(phase) * _WindStrength * tipMask;
                posWS.z += cos(phase * 0.88 + 0.6) * (_WindStrength * 0.72) * tipMask;

                int count = min(_MobaBushActorCount, 12);
                for (int i = 0; i < count; i++)
                {
                    float4 actor = _MobaBushActors[i];
                    float rad = max(actor.w * 0.80, 0.001);
                    float2 delta = posWS.xz - actor.xz;
                    float dist = length(delta);
                    if (dist < rad)
                    {
                        float t = 1.0 - (dist / rad);
                        float push = t * t * 0.48 * bendMask;
                        float2 dir = dist > 0.03 ? (delta / dist) : float2(0.7, 0.7);
                        posWS.xz += dir * push;
                        posWS.y -= push * 0.28;
                    }
                }

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = input.color;
                output.tip = (half)tipMask;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 albedo = input.color.rgb;
                // Deep soil root grounding transitioning softly into natural sunlit woodland foliage tips
                albedo *= lerp(0.50h, 0.96h, input.tip);

                float3 n = normalize(input.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half ndl = saturate(dot(n, mainLight.direction) * 0.50h + 0.50h);
                half lit = ndl * lerp(0.44h, 1.0h, mainLight.shadowAttenuation);
                half3 direct = lerp(_ShadeColor.rgb * 0.86h, half3(0.96h, 0.95h, 0.86h), lit) * mainLight.color;
                half3 backlit = half3(0.06h, 0.10h, 0.03h) * input.tip * mainLight.shadowAttenuation;
                half3 ambient = lerp(_MobaAmbientGround.rgb, _MobaAmbientSky.rgb, 0.48h) * lerp(0.78h, 1.0h, mainLight.shadowAttenuation);

                half3 color = albedo * (direct + ambient + backlit);

                #if defined(_ADDITIONAL_LIGHTS)
                uint lightCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < lightCount; ++li)
                {
                    Light addLight = GetAdditionalLight(li, input.positionWS);
                    color += albedo * addLight.color * (addLight.distanceAttenuation * 0.42h);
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
