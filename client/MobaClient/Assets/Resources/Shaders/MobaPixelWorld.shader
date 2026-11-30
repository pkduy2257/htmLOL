// Lớp pixel 2.5D toàn màn hình (chỉ chạy khi F8 bật). Hai pass dùng cùng một vật liệu:
//   Pass 0: hạ độ phân giải, lấy trung bình 4 điểm trong ô pixel rồi lượng tử hóa độ sáng (khoảng 6 bậc), kẹp trần để không cháy trắng.
//   Pass 1: phóng texture thấp lên màn hình bằng lấy mẫu Point để cạnh pixel sắc tuyệt đối.
Shader "Moba/PixelWorld"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "PixelDownsample"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDownsample
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // x = số bậc sáng, y = độ pha lượng tử, z = cạnh ô pixel
            float4 _PixelParams;

            half4 FragDownsample(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 step = _BlitTexture_TexelSize.xy * (_PixelParams.z * 0.25);
                half3 t0 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(-step.x, -step.y)).rgb;
                half3 t1 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(step.x, -step.y)).rgb;
                half3 t2 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(-step.x, step.y)).rgb;
                half3 t3 = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(step.x, step.y)).rgb;
                half3 mean = (t0 + t1 + t2 + t3) * 0.25h;
                // Trung bình thuần làm nét VFX mảnh (vết rạch dày 2 đến 3 điểm) mờ mất khi hạ mẫu; chọn điểm lệch nhất so với trung bình
                // rồi pha 55% để giữ nét sắc kiểu pixel-art mà mảng nền vẫn không lốm đốm.
                half meanLuma = dot(mean, half3(0.299h, 0.587h, 0.114h));
                half d0 = abs(dot(t0, half3(0.299h, 0.587h, 0.114h)) - meanLuma);
                half d1 = abs(dot(t1, half3(0.299h, 0.587h, 0.114h)) - meanLuma);
                half d2 = abs(dot(t2, half3(0.299h, 0.587h, 0.114h)) - meanLuma);
                half d3 = abs(dot(t3, half3(0.299h, 0.587h, 0.114h)) - meanLuma);
                half3 pick = t0;
                half best = d0;
                if (d1 > best) { pick = t1; best = d1; }
                if (d2 > best) { pick = t2; best = d2; }
                if (d3 > best) { pick = t3; }
                half3 c = lerp(mean, pick, 0.55h);

                // Lượng tử hóa độ sáng trong không gian gamma (mũ 0.6) để vùng tối không bị dồn hết về đen; giữ nguyên sắc độ.
                half luma = dot(c, half3(0.299h, 0.587h, 0.114h));
                half steps = max(_PixelParams.x - 1.0h, 1.0h);
                half lifted = pow(max(luma, 0.0001h), 0.6h);
                half quantLifted = floor(lifted * steps + 0.5h) / steps;
                half quantLuma = pow(max(quantLifted, 0.0001h), 1.6666667h);
                half3 quant = c * (quantLuma / max(luma, 0.001h));
                half3 result = lerp(c, quant, _PixelParams.y);
                // Trần 0.96: không cho cháy trắng.
                result = min(result, half3(0.96h, 0.96h, 0.96h));
                return half4(result, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "PixelUpscale"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragUpscale
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half4 FragUpscale(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, input.texcoord);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
