// Shader hiệu ứng phát sáng cho URP: cộng màu (additive), không ghi độ sâu, sáng mạnh ở rìa như bong bóng năng lượng.
// Pha màu về đen là hiệu ứng biến mất hẳn, nên EffectsLayer chỉ cần giảm màu theo thời gian.
Shader "Moba/Glow"
{
    Properties
    {
        _BaseColor("Màu", Color) = (1, 1, 1, 1)
        _Core("Độ sáng lõi", Float) = 0.35
        _Rim("Độ sáng rìa", Float) = 1.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Core;
                half _Rim;
            CBUFFER_END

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

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half edge = pow(1.0 - saturate(abs(dot(normal, viewDirection))), 2.0);
                half3 color = _BaseColor.rgb * (_Core + _Rim * edge);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
