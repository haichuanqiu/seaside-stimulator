using System.Collections.Generic;
using PearlTide.Presentation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Editor
{
    // Keep a single version of each expensive pass. No mobile variant in normal builds.
    sealed class PearlWebShaderVariants : IPreprocessShaders
    {
        public int callbackOrder => 0;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> variants)
        {
            bool water = shader.name == "PearlTide/GoodWater/Physical Lagoon" &&
                (snippet.passName == "AboveWater" || snippet.passName == "WaterColumn");
            bool sand = shader.name == "PearlTide/GoodWater/Sandy Seabed" && snippet.passName == "ForwardLit";
            bool exposure = shader.name == "Hidden/CoralBay/IslandExposure" && snippet.passName == "Expose";
            if (!water && !sand && !exposure) return;
            bool lite = EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL && IslandGameSessionEditor.IsLowMemoryBuild;
            var keyword = new ShaderKeyword(PearlWebProfile.ShaderKeyword);
            for (int i = variants.Count - 1; i >= 0; --i)
                if (variants[i].shaderKeywordSet.IsEnabled(keyword) != lite) variants.RemoveAt(i);
        }
    }
}
