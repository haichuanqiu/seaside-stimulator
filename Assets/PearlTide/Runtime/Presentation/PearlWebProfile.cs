using System;
using UnityEngine;

namespace PearlTide.Presentation
{
    // The importer, page generator and player read the same build choice.
    [Serializable]
    public sealed class PearlWebProfile
    {
        public const string Resource = "PearlTide/WebBuild";
        public const string ShaderKeyword = "PEARL_WEB_LITE";
        public bool iPadLowMemory;
        public static bool LowMemory { get; private set; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Initialize()
        {
            var settings = Resources.Load<TextAsset>(Resource);
            LowMemory = settings && JsonUtility.FromJson<PearlWebProfile>(settings.text).iPadLowMemory;
            if (!LowMemory) return;
            Shader.EnableKeyword(ShaderKeyword);
            Application.targetFrameRate = 30;
            QualitySettings.antiAliasing = 0;
            QualitySettings.globalTextureMipmapLimit = 1;
        }
#endif
    }
}
