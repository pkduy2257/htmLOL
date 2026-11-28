using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Moba.Client.Editor
{
    /// <summary>
    /// Safely applies the LOL-PERF-UNITY6-WEBGL-V1.1 Default WebGL preset to URP 17.3.0 assets
    /// via Unity's SerializedObject API (zero manual YAML edits, preserves all GUIDs and references).
    /// </summary>
    public static class WebGLPerfPreset
    {
        private static readonly string[] RpAssetPaths = new string[]
        {
            "Assets/Settings/PC_RPAsset.asset",
            "Assets/Settings/Mobile_RPAsset.asset"
        };

        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";

        [MenuItem("Moba/Apply WebGL Performance Preset (Full Quality PC)")]
        public static void ApplyDefaultWebGLPreset()
        {
            ApplyFullQualityToPcAsset("Assets/Settings/PC_RPAsset.asset");
            ApplyToRpAsset("Assets/Settings/Mobile_RPAsset.asset");
            DisableSsaoOnRenderer(PcRendererPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[WebGLPerfPreset] Applied WebGL Full Quality URP 17.3.0 preset to PC_RPAsset (Depth=On, Opaque=On/2xBilinear, HDR=On, ColorGrading=HDR/32, Shadow=1024/34m/LowSoft, SRPBatcher=On).");
        }

        private static void ApplyFullQualityToPcAsset(string assetPath)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                Debug.LogWarning("[WebGLPerfPreset] Missing RP asset: " + assetPath);
                return;
            }

            SerializedObject so = new SerializedObject(asset);
            SetInt(so, "m_MainLightShadowmapResolution", 1024);
            SetFloat(so, "m_ShadowDistance", 34f);
            SetInt(so, "m_ShadowCascadeCount", 1);
            SetInt(so, "m_SoftShadowQuality", 1); // Low Soft
            SetInt(so, "m_RequireDepthTexture", 1);
            SetInt(so, "m_RequireOpaqueTexture", 1);
            SetInt(so, "m_OpaqueDownsampling", 2); // 2x Bilinear
            SetInt(so, "m_SupportsHDR", 1);
            SetInt(so, "m_MSAA", 1);
            SetInt(so, "m_ColorGradingMode", 1); // HDR
            SetInt(so, "m_ColorGradingLutSize", 32);
            SetInt(so, "m_UseSRPBatcher", 1);
            SetInt(so, "m_AdditionalLightsPerObjectLimit", 4);
            SetInt(so, "m_AdditionalLightShadowsSupported", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void ApplyToRpAsset(string assetPath)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            if (asset == null)
            {
                Debug.LogWarning("[WebGLPerfPreset] Missing RP asset: " + assetPath);
                return;
            }

            SerializedObject so = new SerializedObject(asset);
            SetInt(so, "m_MainLightShadowmapResolution", 1024);
            SetInt(so, "m_ShadowCascadeCount", 1);
            SetInt(so, "m_SoftShadowQuality", 1); // Low
            SetInt(so, "m_RequireDepthTexture", 0);
            SetInt(so, "m_RequireOpaqueTexture", 0);
            SetInt(so, "m_SupportsHDR", 0);
            SetInt(so, "m_MSAA", 1);
            SetInt(so, "m_ColorGradingMode", 0); // LDR
            SetInt(so, "m_ColorGradingLutSize", 16);
            SetInt(so, "m_UseSRPBatcher", 1);
            SetInt(so, "m_AdditionalLightsPerObjectLimit", 4);
            SetInt(so, "m_AdditionalLightShadowsSupported", 0);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static void DisableSsaoOnRenderer(string rendererPath)
        {
            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(rendererPath);
            if (subAssets == null || subAssets.Length == 0)
            {
                return;
            }
            for (int i = 0; i < subAssets.Length; i++)
            {
                ScriptableRendererFeature feature = subAssets[i] as ScriptableRendererFeature;
                if (feature != null && feature.name.Contains("AmbientOcclusion"))
                {
                    SerializedObject fso = new SerializedObject(feature);
                    SerializedProperty activeProp = fso.FindProperty("m_Active");
                    if (activeProp != null)
                    {
                        activeProp.boolValue = false;
                        fso.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(feature);
                    }
                }
            }
        }

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                return;
            }
            if (prop.propertyType == SerializedPropertyType.Boolean)
            {
                prop.boolValue = value != 0;
            }
            else if (prop.propertyType == SerializedPropertyType.Integer || prop.propertyType == SerializedPropertyType.Enum)
            {
                prop.intValue = value;
            }
        }

        private static void SetFloat(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                return;
            }
            if (prop.propertyType == SerializedPropertyType.Float)
            {
                prop.floatValue = value;
            }
        }
    }
}
