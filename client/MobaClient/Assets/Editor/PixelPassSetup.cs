using Moba.Client.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Moba.Client.Editor
{
    /// <summary>
    /// Thêm PixelatedWorldFeature vào PC_Renderer bằng SerializedObject (giữ nguyên GUID và tham chiếu, chạy lặp lại không nhân đôi).
    /// Feature mặc định tắt; F8 trong trận mới bật nên pipeline Riot 3D không đổi khi chưa bấm.
    /// </summary>
    public static class PixelPassSetup
    {
        private const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";

        [MenuItem("Moba/Add Pixelated World Feature")]
        public static void EnsureFeature()
        {
            UniversalRendererData data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (data == null)
            {
                Debug.LogWarning("[PixelPassSetup] Thiếu renderer: " + PcRendererPath);
                return;
            }
            for (int i = 0; i < data.rendererFeatures.Count; i++)
            {
                if (data.rendererFeatures[i] is PixelatedWorldFeature)
                {
                    return;
                }
            }

            PixelatedWorldFeature feature = ScriptableObject.CreateInstance<PixelatedWorldFeature>();
            feature.name = "PixelatedWorldFeature";
            AssetDatabase.AddObjectToAsset(feature, data);
            feature.SetActive(false);

            SerializedObject so = new SerializedObject(data);
            SerializedProperty features = so.FindProperty("m_RendererFeatures");
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize += 1;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;

            string guid;
            long localId;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out guid, out localId);
            map.arraySize += 1;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[PixelPassSetup] Đã thêm PixelatedWorldFeature (tắt mặc định) vào " + PcRendererPath);
        }
    }
}
