// Unified Authentic Riot VFX Shader [STEP-06D.3 — 3 RIOT SHADER MODES & 100% SRP BATCHER]
// - Strictly 1 single shader for ALL 3D VFX (Yasuo, Lee Sin ASU, Zed, Map11 Braziers, Minions, Turret, Summoners)
// - 100% URP SRP Batcher compatible (ALL per-material properties declared inside UnityPerMaterial CBUFFER, 0-MPB)
// - Static shader keyword variants (#pragma shader_feature_local) — zero dynamic mode branching on WebGL2 Intel UHD:
//   1) Default                : Standard Riot stylized / full-color VFX (NO _CameraOpaqueTexture sample)
//   2) _MODE_MASK_EROSION     : R/Luminance mask + lifetime/UV-scroll smoothstep erosion + V-edge soft fade + .bin tint only
//   3) _MODE_DISTORTION_ONLY  : Pure transparent _CameraOpaqueTexture refraction (ONLY variant sampling opaque texture)
//   4) _MODE_DARK_INK         : Pure black RGB=(0,0,0) with dense eroded shadow alpha (Zed E/W/Q)
Shader "Moba/VfxStylized"
{
    Properties
    {
        [MainTexture] _BaseMap("Riot VFX Atlas 2048", 2D) = "white" {}
        _ShadowColor("Shadow / Ink Color", Color) = (0.16, 0.22, 0.28, 1.0)
        _MidColor("Mid Stylized Color", Color) = (0.58, 0.80, 0.86, 1.0)
        _CoreColor("Core / Full-Color Tint", Color) = (0.94, 0.98, 1.0, 1.0)
        _FresnelColor("Fresnel Rim Color", Color) = (0.72, 0.92, 0.96, 1.0)
        _TileRect("Primary Atlas Rect (scaleX, scaleY, offX, offY)", Vector) = (0.125, 0.125, 0.002, 0.002)
        _ScrollParams("Primary Repeat & Scroll (repU, repV, spdU, spdV)", Vector) = (1.0, 1.0, 0.0, 0.0)
        _FlipbookParams("Flipbook Grid (cols, rows, fps, enabled)", Vector) = (1.0, 1.0, 12.0, 0.0)
        _NoiseRect("Noise Atlas Rect (scaleX, scaleY, offX, offY)", Vector) = (0.125, 0.125, 0.002, 0.873)
        _NoiseScroll("Noise Repeat & Scroll (repU, repV, spdU, spdV)", Vector) = (1.0, 1.0, 0.3, -0.7)
        _DistortStrength("UV Domain Distortion", Range(0.0, 0.25)) = 0.02
        _Erosion("Alpha Erosion Threshold", Range(0.0, 0.95)) = 0.06
        _ErosionSoftness("Soft Edge Feather", Range(0.02, 0.55)) = 0.16
        _NoiseStrength("Noise Erosion Weight", Range(0.0, 1.0)) = 0.15
        _VFadeEdge("Vertical V-Edge Soft Fade", Range(0.0, 0.45)) = 0.0
        _FresnelPower("Fresnel Power", Range(0.5, 8.0)) = 2.6
        _FresnelStrength("Fresnel Strength", Range(0.0, 2.5)) = 0.35
        _CenterAlphaScale("Center Opacity Scale (for Fresnel Barriers)", Range(0.0, 1.0)) = 1.0
        _ColorMode("Color Mode (0=3-Stop Ramp, 1=Full-Color Riot Tex)", Float) = 1.0
        _Alpha("Overall Opacity", Range(0.0, 1.5)) = 0.90
        _Intensity("Color Intensity", Range(0.2, 4.0)) = 1.08
        _SoftParticleFade("Soft Particle Depth Fade", Range(0.0, 4.0)) = 1.25
        _RefractionStrength("Opaque Texture Refraction", Range(0.0, 0.12)) = 0.0
        _HdrBoost("HDR Bloom Boost", Range(0.5, 4.0)) = 1.0
        _DarkInkMode("Dark-Ink Density Flag (Legacy Compat)", Float) = 0.0
        _UseScrollWrap("Wrap Primary UV (0=Clamp, 1=Wrap)", Float) = 0.0
        _VertexUvMode("Vertex UV Mode (0=MaterialTileRect, 1=DirectAtlasUV+VertexRGBA)", Float) = 0.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend("Dst Blend", Float) = 10
        [Enum(UnityEngine.Rendering.CullMode)] _CullMode("Cull Mode", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "MobaVfxStylizedForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest LEqual
            Cull [_CullMode]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_local _ _MODE_MASK_EROSION _MODE_DISTORTION_ONLY _MODE_DARK_INK

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #if defined(_MODE_DISTORTION_ONLY)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #endif

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _ShadowColor;
                half4 _MidColor;
                half4 _CoreColor;
                half4 _FresnelColor;
                float4 _TileRect;
                float4 _ScrollParams;
                float4 _FlipbookParams;
                float4 _NoiseRect;
                float4 _NoiseScroll;
                half _DistortStrength;
                half _Erosion;
                half _ErosionSoftness;
                half _NoiseStrength;
                half _VFadeEdge;
                half _FresnelPower;
                half _FresnelStrength;
                half _CenterAlphaScale;
                half _ColorMode;
                half _Alpha;
                half _Intensity;
                half _SoftParticleFade;
                half _RefractionStrength;
                half _HdrBoost;
                half _DarkInkMode;
                half _UseScrollWrap;
                half _VertexUvMode;
                half _SrcBlend;
                half _DstBlend;
                half _CullMode;
            CBUFFER_END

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
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                half4 color : TEXCOORD3;
                float eyeZ : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.uv = input.uv;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                output.color = input.color;
                // True positive camera-space eye depth (works identically across OpenGLES3 WebGL2 & D3D11)
                output.eyeZ = -posInputs.positionVS.z;
                return output;
            }

            half ComputeSoftDepthFade(float4 positionCS, float partEyeZ)
            {
                if (_SoftParticleFade <= 0.01h)
                {
                    return 1.0h;
                }
                float2 screenUV = GetNormalizedScreenSpaceUV(positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                #if UNITY_REVERSED_Z
                if (rawDepth <= 0.0001) return 1.0h;
                #else
                if (rawDepth >= 0.9999) return 1.0h;
                #endif
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float deltaZ = sceneEyeZ - partEyeZ;
                if (deltaZ < -0.5) return 1.0h;
                return (half)saturate((max(0.0, deltaZ) + 0.14) * (float)_SoftParticleFade);
            }

            half3 SoftToneClamp(half3 c)
            {
                // Strict Reinhard shoulder + luminance ceiling prevents white blowout (R,G,B > 240) under URP ACES + Bloom
                // while preserving crisp Riot cyan/steel chroma (#7EDBEA / #28A6EE) and crimson edges (#D81E24).
                half peak = max(c.r, max(c.g, c.b));
                half3 mapped = c / (1.0h + peak * 0.40h);
                return min(mapped, half3(0.88h, 0.91h, 0.93h));
            }

            half4 SampleSecondCounterLayer(float2 uv, float t, half4 noiseTex)
            {
                // Single-Pass Multi-Layer counter-scrolling secondary flow inside the same Atlas tile (0 extra DrawCall/SetPass)
                float2 uvWarp2 = (noiseTex.gb * 2.0 - 1.0) * (_DistortStrength * 1.15);
                float2 counterVel = float2(-_ScrollParams.z * 0.85, -_ScrollParams.w * 1.15);
                float2 raw2 = (uv + uvWarp2 + float2(0.37, 0.21)) * (_ScrollParams.xy * 1.28) + t * counterVel;
                float2 local2 = lerp(saturate(raw2), frac(raw2), _UseScrollWrap);
                float2 safe2 = lerp(float2(0.006, 0.006), float2(0.994, 0.994), saturate(local2));
                float2 atlasUv2 = _TileRect.zw + safe2 * _TileRect.xy;
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, atlasUv2);
            }

            half4 SamplePrimaryAtlas(float2 uv, float t, out half4 noiseTex)
            {
                if (_DistortStrength > 0.001h || _NoiseStrength > 0.001h)
                {
                    float2 localNoise = frac(uv * _NoiseScroll.xy + t * _NoiseScroll.zw);
                    float2 atlasUvNoise = _NoiseRect.zw + localNoise * _NoiseRect.xy;
                    noiseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, atlasUvNoise);
                }
                else
                {
                    noiseTex = half4(0.5h, 0.5h, 0.5h, 1.0h);
                }

                float2 uvWarp = (noiseTex.rg * 2.0 - 1.0) * _DistortStrength;
                float2 rawPrimary = (uv + uvWarp) * _ScrollParams.xy + t * _ScrollParams.zw;
                float2 localPrimary = lerp(saturate(rawPrimary), frac(rawPrimary), _UseScrollWrap);

                if (_FlipbookParams.w > 0.5)
                {
                    float cols = max(1.0, _FlipbookParams.x);
                    float rows = max(1.0, _FlipbookParams.y);
                    float totalFrames = cols * rows;
                    float frameIdx = floor(fmod(max(0.0, t * _FlipbookParams.z), totalFrames));
                    float col = fmod(frameIdx, cols);
                    float rowFromTop = floor(frameIdx / cols);
                    float rowFromBottom = (rows - 1.0) - rowFromTop;
                    float2 subUv = lerp(0.02, 0.98, saturate(localPrimary));
                    localPrimary = float2((col + subUv.x) / cols, (rowFromBottom + subUv.y) / rows);
                }

                float2 safeLocal = lerp(float2(0.006, 0.006), float2(0.994, 0.994), saturate(localPrimary));
                float2 atlasUv = _TileRect.zw + safeLocal * _TileRect.xy;
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, atlasUv);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y;

                // =========================================================================
                // MODE 1: _MODE_DISTORTION_ONLY (Pure transparent OpaqueTexture refraction)
                // Only variant permitted to sample _CameraOpaqueTexture — ZERO opaque paint!
                // =========================================================================
                #if defined(_MODE_DISTORTION_ONLY)
                {
                    if (_VertexUvMode > 0.5h)
                    {
                        half4 texDirect = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                        half shapeD = max(texDirect.a, dot(texDirect.rgb, half3(0.299h, 0.587h, 0.114h))) * input.color.a;
                        half maskD = smoothstep(_Erosion, _Erosion + max(_ErosionSoftness, 0.08h), shapeD);
                        half preAlphaD = saturate(maskD * _Alpha);
                        clip(preAlphaD - 0.010h);
                        half alphaD = preAlphaD * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                        clip(alphaD - 0.010h);
                        float2 screenUvD = GetNormalizedScreenSpaceUV(input.positionCS);
                        float2 refractD = (texDirect.rg * 2.0 - 1.0) * (float)_RefractionStrength * (float)alphaD;
                        half3 sceneD = SampleSceneColor(saturate(screenUvD + refractD));
                        return half4(sceneD + half3(0.06h, 0.16h, 0.22h) * alphaD, alphaD);
                    }

                    half4 noiseTex;
                    half4 texSample = SamplePrimaryAtlas(input.uv, t, noiseTex);

                    half shape = max(texSample.a, dot(texSample.rgb, half3(0.299h, 0.587h, 0.114h))) * input.color.a;
                    half mask = smoothstep(_Erosion, _Erosion + max(_ErosionSoftness, 0.08h), shape);
                    half vFade = _VFadeEdge > 0.001h
                        ? (smoothstep(0.0h, _VFadeEdge, (half)input.uv.y) * smoothstep(1.0h, 1.0h - _VFadeEdge, (half)input.uv.y))
                        : 1.0h;

                    half preAlpha = saturate(mask * vFade * _Alpha);
                    clip(preAlpha - 0.010h);
                    half finalAlpha = preAlpha * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                    clip(finalAlpha - 0.010h);

                    float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    float2 refractOffset = (noiseTex.rg * 2.0 - 1.0) * (float)_RefractionStrength * (float)finalAlpha;
                    half3 sceneCol = SampleSceneColor(saturate(screenUV + refractOffset));
                    half ndotvD = abs(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                    half rimD = pow(saturate(1.0h - ndotvD), 2.6h) * 0.35h * finalAlpha;
                    return half4(sceneCol + half3(0.25h, 0.78h, 0.95h) * rimD, finalAlpha);
                }

                // =========================================================================
                // MODE 2: _MODE_MASK_EROSION (Yasuo Q1/Q2/Q3/W/E & Zed crimson edge slashes)
                // Sharp R/luma mask erosion + HDR Edge-Rim highlight + Fresnel Rim on 3D meshes.
                // =========================================================================
                #elif defined(_MODE_MASK_EROSION)
                {
                    if (_VertexUvMode > 0.5h)
                    {
                        half4 texDirect = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                        half lumaD = max(texDirect.r, dot(texDirect.rgb, half3(0.299h, 0.587h, 0.114h)));
                        half maskVal = max(lumaD, texDirect.a * 0.85h) * texDirect.a;
                        half lifeThreshold = saturate(_Erosion + (1.0h - input.color.a) * 0.35h);
                        half eroded = smoothstep(lifeThreshold, lifeThreshold + max(_ErosionSoftness, 0.05h), maskVal);
                        half preAlphaDirect = saturate(eroded * input.color.a * _Alpha);
                        clip(preAlphaDirect - 0.010h);
                        half alphaDirect = preAlphaDirect * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                        clip(alphaDirect - 0.010h);
                        half edgeRim = smoothstep(0.02h, 0.34h, eroded) * (1.0h - smoothstep(0.40h, 0.86h, eroded));
                        half coreBand = smoothstep(0.58h, 0.94h, eroded);
                        half3 baseTint = _CoreColor.rgb * input.color.rgb;
                        half3 rimLift = lerp(baseTint, half3(0.90h, 0.94h, 0.96h), 0.44h) * (edgeRim * 0.80h + coreBand * 0.34h);
                        half3 rgbDirect = SoftToneClamp((baseTint + rimLift) * (_Intensity * min(_HdrBoost, 1.85h)));
                        return half4(rgbDirect, alphaDirect);
                    }

                    half vFade = _VFadeEdge > 0.001h
                        ? (smoothstep(0.0h, _VFadeEdge, (half)input.uv.y) * smoothstep(1.0h, 1.0h - _VFadeEdge, (half)input.uv.y))
                        : 1.0h;

                    half4 noiseTex;
                    half4 texSample = SamplePrimaryAtlas(input.uv, t, noiseTex);
                    half luma1 = max(max(texSample.r, dot(texSample.rgb, half3(0.299h, 0.587h, 0.114h))), texSample.a * 0.85h);
                    half rawMask1 = luma1 * texSample.a;

                    // Single-Pass Dual-Layer counter-scrolling merge when UV wrap is enabled on 3D meshes
                    half rawMask = rawMask1;
                    if (_UseScrollWrap > 0.5h)
                    {
                        half4 texSample2 = SampleSecondCounterLayer(input.uv, t, noiseTex);
                        half luma2 = max(max(texSample2.r, dot(texSample2.rgb, half3(0.299h, 0.587h, 0.114h))), texSample2.a * 0.85h);
                        half rawMask2 = luma2 * texSample2.a;
                        rawMask = max(rawMask1, rawMask2 * 0.82h) + (rawMask1 * rawMask2 * 0.30h);
                    }

                    half erosionNoise = lerp(1.0h, saturate(noiseTex.b * 1.28h + 0.10h), _NoiseStrength);
                    half lifeThreshold = saturate(_Erosion + (1.0h - input.color.a) * 0.42h);
                    half erodedMask = smoothstep(lifeThreshold, lifeThreshold + max(_ErosionSoftness, 0.05h), rawMask * erosionNoise);

                    half fresnelRaw = 0.0h;
                    half fresnel = 0.0h;
                    if (_FresnelStrength > 0.001h || _CenterAlphaScale < 0.999h)
                    {
                        half ndotv = abs(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                        fresnelRaw = pow(saturate(1.0h - ndotv), _FresnelPower);
                        fresnel = fresnelRaw * _FresnelStrength * smoothstep(0.02h, 0.24h, erodedMask);
                    }
                    half coreBand = smoothstep(0.58h, 0.94h, erodedMask);
                    half bodyAlpha = erodedMask * lerp(_CenterAlphaScale, 1.0h, saturate(fresnelRaw * 1.35h + coreBand * 0.65h));
                    half preAlpha = saturate((bodyAlpha + fresnel * 0.55h) * vFade * input.color.a * _Alpha);
                    clip(preAlpha - 0.010h);
                    half finalAlpha = preAlpha * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                    clip(finalAlpha - 0.010h);

                    half edgeRim = smoothstep(0.02h, 0.34h, erodedMask) * (1.0h - smoothstep(0.38h, 0.84h, erodedMask));
                    half3 baseRgb = _CoreColor.rgb * input.color.rgb;
                    half3 edgeRgb = _FresnelColor.rgb * (edgeRim * 0.86h + fresnel * 0.92h);
                    half3 coreRgb = lerp(baseRgb, half3(0.62h, 0.93h, 0.98h), 0.26h) * (coreBand * 0.30h);
                    half3 tintRgb = SoftToneClamp((baseRgb + edgeRgb + coreRgb) * (_Intensity * min(_HdrBoost, 1.85h)));
                    return half4(tintRgb, finalAlpha);
                }

                // =========================================================================
                // MODE 3: _MODE_DARK_INK (Zed E / W / Q / R pure ink-black #09080B core + crimson #9E2C25 rim)
                // Single-Pass Dual-Layer counter-scrolling ink wisps framed by sharp dark-crimson/violet edge.
                // =========================================================================
                #elif defined(_MODE_DARK_INK)
                {
                    if (_VertexUvMode > 0.5h)
                    {
                        half4 texDirect = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                        half maskInk = smoothstep(_Erosion, _Erosion + max(_ErosionSoftness, 0.10h), texDirect.a);
                        half denseAlpha = saturate(sqrt(max(maskInk, 0.0001h)) * 1.85h);
                        half preAlphaDirect = saturate(denseAlpha * input.color.a * _Alpha);
                        clip(preAlphaDirect - 0.010h);
                        half alphaDirect = preAlphaDirect * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                        clip(alphaDirect - 0.010h);
                        half coreInk = smoothstep(0.32h, 0.72h, maskInk);
                        half rimBand = smoothstep(0.03h, 0.34h, maskInk) * (1.0h - coreInk);
                        half3 rimCol = lerp(half3(0.64h, 0.16h, 0.15h), input.color.rgb * 1.35h, 0.55h);
                        half3 inkRgb = half3(0.03h, 0.02h, 0.04h) * coreInk + rimCol * (rimBand * 1.45h);
                        return half4(SoftToneClamp(inkRgb), alphaDirect);
                    }

                    half4 noiseTex;
                    half4 texSample = SamplePrimaryAtlas(input.uv, t, noiseTex);
                    half shape = texSample.a * input.color.a;
                    if (_UseScrollWrap > 0.5h)
                    {
                        half4 texSample2 = SampleSecondCounterLayer(input.uv, t, noiseTex);
                        shape = max(shape, texSample2.a * input.color.a * 0.82h);
                    }

                    half erosionNoise = lerp(1.0h, saturate(noiseTex.b * 1.24h + 0.12h), _NoiseStrength);
                    half alphaMask = smoothstep(_Erosion, _Erosion + max(_ErosionSoftness, 0.09h), shape * erosionNoise);
                    half denseAlpha = saturate(sqrt(max(alphaMask, 0.0001h)) * 1.88h);
                    half preAlpha = saturate(denseAlpha * _Alpha);
                    clip(preAlpha - 0.010h);
                    half finalAlpha = preAlpha * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                    clip(finalAlpha - 0.010h);

                    half coreInk = smoothstep(0.34h, 0.74h, alphaMask);
                    half rimBand = smoothstep(0.04h, 0.36h, alphaMask) * (1.0h - coreInk);
                    half fresnel = 0.0h;
                    if (_FresnelStrength > 0.001h)
                    {
                        half ndotv = abs(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                        fresnel = pow(saturate(1.0h - ndotv), _FresnelPower) * _FresnelStrength * (1.0h - coreInk * 0.45h);
                    }
                    half3 rimCol = lerp(half3(0.58h, 0.06h, 0.08h), _FresnelColor.rgb * 0.72h, 0.35h);
                    half3 inkRgb = half3(0.015h, 0.010h, 0.022h) * coreInk + rimCol * (rimBand * 1.15h + fresnel * 0.75h);
                    return half4(SoftToneClamp(inkRgb), finalAlpha);
                }

                // =========================================================================
                // MODE 0: DEFAULT (Standard stylized / full-color Riot VFX — NO OpaqueTexture)
                // =========================================================================
                #else
                {
                    if (_VertexUvMode > 0.5h)
                    {
                        half4 texDirect = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                        half preAlphaDirect = saturate(texDirect.a * input.color.a * _Alpha);
                        clip(preAlphaDirect - 0.010h);
                        half alphaDirect = preAlphaDirect * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                        clip(alphaDirect - 0.010h);
                        half3 rgbDirect = SoftToneClamp(texDirect.rgb * input.color.rgb * (_Intensity * min(_HdrBoost, 1.75h)));
                        return half4(rgbDirect, alphaDirect);
                    }

                    half4 noiseTex;
                    half4 texSample = SamplePrimaryAtlas(input.uv, t, noiseTex);

                    half shape = texSample.a * input.color.a;
                    half erosionNoise = lerp(1.0h, saturate(noiseTex.b * 1.18h + 0.16h), _NoiseStrength);
                    half combined = shape * erosionNoise;
                    half alphaMask = smoothstep(_Erosion, _Erosion + _ErosionSoftness, combined);

                    half vFade = _VFadeEdge > 0.001h
                        ? (smoothstep(0.0h, _VFadeEdge, (half)input.uv.y) * smoothstep(1.0h, 1.0h - _VFadeEdge, (half)input.uv.y))
                        : 1.0h;

                    half luma = dot(texSample.rgb, half3(0.299h, 0.587h, 0.114h));
                    half fresnelRaw = 0.0h;
                    half fresnel = 0.0h;
                    if (_FresnelStrength > 0.001h || _CenterAlphaScale < 0.999h)
                    {
                        half ndotv = abs(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                        fresnelRaw = pow(saturate(1.0h - ndotv), _FresnelPower);
                        half fresnelGate = lerp(1.0h, smoothstep(0.02h, 0.24h, alphaMask), step(0.5h, _CenterAlphaScale));
                        fresnel = fresnelRaw * _FresnelStrength * fresnelGate;
                    }

                    half bodyOpacity = alphaMask * vFade * lerp(_CenterAlphaScale, 1.0h, saturate(fresnelRaw * 1.35h + luma * 0.65h));
                    half preAlpha = saturate((bodyOpacity + fresnel * 0.62h * input.color.a) * _Alpha);
                    clip(preAlpha - 0.010h);
                    half finalAlpha = preAlpha * ComputeSoftDepthFade(input.positionCS, input.eyeZ);
                    clip(finalAlpha - 0.010h);

                    half3 baseRgb = _ColorMode >= 0.5h
                        ? (texSample.rgb * _CoreColor.rgb)
                        : lerp(lerp(_ShadowColor.rgb, _MidColor.rgb, smoothstep(0.08h, 0.60h, luma)), _CoreColor.rgb, smoothstep(0.55h, 0.92h, luma));
                    half3 finalRgb = SoftToneClamp((baseRgb * input.color.rgb + _FresnelColor.rgb * fresnel) * (_Intensity * min(_HdrBoost, 1.75h)));
                    return half4(finalRgb, finalAlpha);
                }
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
