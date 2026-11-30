using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Moba.Client.Editor
{
    /// <summary>
    /// Build bản web để thử trên máy dev. Gọi từ menu Moba hoặc dòng lệnh:
    /// Unity.exe -batchmode -quit -projectPath client/MobaClient -buildTarget WebGL -executeMethod Moba.Client.Editor.WebBuild.BuildDevelopment
    /// </summary>
    public static class WebBuild
    {
        private const string OutputPath = "Builds/Web";

        [MenuItem("Moba/Build Web (dev)")]
        public static void BuildDevelopment()
        {
            WebGLPerfPreset.ApplyDefaultWebGLPreset();
            PixelPassSetup.EnsureFeature();
            // Dev Profile [WAVE-1D]: fast Gzip compression + DecompressionFallback so daily dev/Playwright loops stay fast.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.nameFilesAsHashes = false;
            PlayerSettings.WebGL.decompressionFallback = true;
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.BuildTimes;
            RunWebBuild("dev");
        }

        [MenuItem("Moba/Build Web (release - Brotli)")]
        public static void BuildRelease()
        {
            WebGLPerfPreset.ApplyDefaultWebGLPreset();
            PixelPassSetup.EnsureFeature();
            // Release Profile [WAVE-1D]: Brotli (.br) + hashed immutable filenames + no JS decompression fallback.
            // Use DiskSize (non-LTO) so wasm-ld stays well within dev-machine RAM instead of hitting LLVM OOM during full LTO.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.decompressionFallback = false;
            UnityEditor.WebGL.UserBuildSettings.codeOptimization = UnityEditor.WebGL.WasmCodeOptimization.DiskSize;
            RunWebBuild("release");
        }

        private static void RunWebBuild(string profileName)
        {
            PlayerSettings.runInBackground = true;
            // Trang riêng trong Assets/WebGLTemplates/Moba: toàn màn hình, tắt menu chuột phải, mở cầu nối cho smoke test.
            PlayerSettings.WebGL.template = "PROJECT:Moba";

            string[] scenes = CollectEnabledScenes();
            if (scenes.Length == 0)
            {
                Debug.LogError("Không có scene nào được bật trong Build Settings.");
                ExitWithCode(1);
                return;
            }

            BuildPlayerOptions options = new BuildPlayerOptions();
            options.scenes = scenes;
            options.locationPathName = OutputPath;
            options.target = BuildTarget.WebGL;
            options.options = BuildOptions.None;

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Build web thất bại: " + summary.result + ", " + summary.totalErrors + " lỗi.");
                ExitWithCode(1);
                return;
            }

            Debug.Log("Build web xong (" + profileName + ") tại " + OutputPath + ", dung lượng " + (summary.totalSize / (1024 * 1024)) + " MB.");
        }

        private static string[] CollectEnabledScenes()
        {
            List<string> scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled)
                {
                    scenes.Add(scene.path);
                }
            }
            return scenes.ToArray();
        }

        /// <summary>
        /// Chỉ thoát khi chạy bằng dòng lệnh; trong editor thì giữ cửa sổ mở để đọc lỗi.
        /// </summary>
        private static void ExitWithCode(int code)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(code);
            }
        }
    }
}
