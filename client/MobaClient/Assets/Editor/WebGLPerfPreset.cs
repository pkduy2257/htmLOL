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

        [MenuItem("Moba/Apply WebGL Performance Preset (Default WebGL)")]
        public static void ApplyDefaultWebGLPreset()
        {
            for (int i = 0; i < RpAssetPaths.Length; i++)
            {
                ApplyToRpAsset(RpAssetPaths[i]);
            }
            DisableSsaoOnRenderer(PcRendererPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[WebGLPerfPreset] Applied Default WebGL URP 17.3.0 preset (Shadow 1024/1-Cascade/Low, Depth=Off, Opaque=Off, HDR=Off, MSAA=1x, LUT=16, SRPBatcher=On, SSAO=Off).");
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
    }
}
