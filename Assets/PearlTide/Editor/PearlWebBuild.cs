using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace PearlTide.Editor
{
    // Apply only to the imported Web artifact. Source images and other targets stay intact.
    sealed class PearlWebTextures : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/PearlTide/", StringComparison.Ordinal) ||
                !assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return;
            var importer = (TextureImporter)assetImporter;
            if (importer.isReadable || importer.textureShape != TextureImporterShape.Texture2D ||
                importer.spriteImportMode == SpriteImportMode.Multiple) return;
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            int limit = assetPath.Contains("/ItemThumbnails/") ? 128 :
                assetPath.EndsWith("/IslandPaper.png") || assetPath.EndsWith("/IslandSpread.png") ||
                assetPath.EndsWith("/Arrival.png") ? 1024 : 512;
            if (Math.Max(w,h) <= limit || context.selectedBuildTarget != BuildTarget.WebGL) return;

            context.DependsOnSourceAsset(IslandGameSessionEditor.SettingsPath);
            if (!IslandGameSessionEditor.IsLowMemoryBuild) return;
            var platform = importer.GetPlatformTextureSettings("WebGL");
            if (!platform.overridden) platform = importer.GetDefaultPlatformTextureSettings();
            platform.name = "WebGL";
            platform.overridden = true;
            platform.maxTextureSize = Math.Min(limit, platform.maxTextureSize);
            importer.SetPlatformTextureSettings(platform);
        }
    }

    sealed class PearlWebBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL || !IslandGameSessionEditor.IsLowMemoryBuild) return;
            if (!EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path.StartsWith("Assets/PearlTide/", StringComparison.Ordinal))) return;
            var page = Path.Combine(report.summary.outputPath, "index.html");
            if (!File.Exists(page)) return;
            string original = File.ReadAllText(page);
            string updated = ConfigurePage(original);
            if (updated == original && !updated.Contains("PearlTide iPad"))
                Debug.LogWarning("当前网页模板不支持自动限制像素密度，请在创建 Unity 实例前设置 config.devicePixelRatio = 1。");
            else if (updated != original) File.WriteAllText(page, updated);
        }

        // Limit the backing buffer before the WebGL context exists, including iPad desktop UA.
        internal static string ConfigurePage(string html)
        {
            if (html.Contains("PearlTide iPad")) return html;
            var config = Regex.Match(html, @"\b(?:var|let|const)\s+config\s*=\s*\{");
            if (!config.Success) config = Regex.Match(html, @"createUnityInstance\s*\([^,]+,\s*\{");
            if (!config.Success) return html;
            html = html.Insert(config.Index + config.Length,
                "\n        /* PearlTide iPad */ devicePixelRatio: 1, autoSyncPersistentDataPath: true,\n");
            return html.Replace("/iPhone|iPad|iPod|Android/i.test(navigator.userAgent)",
                "(/iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1))");
        }
    }
}
