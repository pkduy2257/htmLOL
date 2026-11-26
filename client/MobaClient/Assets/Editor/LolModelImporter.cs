using UnityEditor;

namespace Moba.Client.Editor
{
    /// <summary>
    /// Cài đặt nhập cho mô hình gốc LMHT (Resources/Models/*.fbx, đổi từ .glb bằng tools/blender/glb_to_fbx.py): hoạt ảnh kiểu Legacy để mã gọi thẳng
    /// Animation.Play theo tên clip (Idle1_Raw, Run1_Raw, Attack1...), không cần Animator Controller; giữ vật liệu và ảnh dán nhúng trong tệp.
    /// </summary>
    public sealed class LolModelImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Models/"))
            {
                return;
            }
            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.globalScale = 1f;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Models/"))
            {
                return;
            }
            ModelImporter importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                // Clip đứng và chạy lặp; đánh, dùng chiêu phát một lần.
                string name = clip.name.ToLowerInvariant();
                clip.loopTime = name.Contains("idle") || name.Contains("run");
                clip.wrapMode = clip.loopTime ? UnityEngine.WrapMode.Loop : UnityEngine.WrapMode.Once;
            }
            importer.clipAnimations = clips;
        }
    }
}
