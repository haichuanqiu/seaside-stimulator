using System.IO;
using PearlTide.Presentation;
using UnityEditor;
using UnityEngine;

namespace PearlTide.Editor
{
    [CustomEditor(typeof(IslandGameSession)), CanEditMultipleObjects]
    sealed class IslandGameSessionEditor : UnityEditor.Editor
    {
        internal const string SettingsPath = "Assets/PearlTide/Resources/" + PearlWebProfile.Resource + ".json";

        internal static bool IsLowMemoryBuild =>
            JsonUtility.FromJson<PearlWebProfile>(File.ReadAllText(SettingsPath)).iPadLowMemory;

        public override void OnInspectorGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("PearlTide · Web 打包", EditorStyles.boldLabel);
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(SettingsPath);
            if (asset)
            {
                bool enabled = JsonUtility.FromJson<PearlWebProfile>(asset.text).iPadLowMemory;
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer))
                {
                    bool selected = EditorGUILayout.Toggle(new GUIContent("iPad 低内存模式",
                        "仅影响 Web 包。自动启用触屏，降低贴图、阴影和水面开销。全项目共用，切换会重新导入 Web 贴图。"), enabled);
                    if (selected != enabled)
                    {
                        File.WriteAllText(SettingsPath, JsonUtility.ToJson(new PearlWebProfile { iPadLowMemory = selected }, true) + "\n");
                        AssetDatabase.ImportAsset(SettingsPath, ImportAssetOptions.ForceSynchronousImport);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            else EditorGUILayout.HelpBox("找不到 " + SettingsPath, MessageType.Error);
            DrawDefaultInspector();
        }
    }
}
