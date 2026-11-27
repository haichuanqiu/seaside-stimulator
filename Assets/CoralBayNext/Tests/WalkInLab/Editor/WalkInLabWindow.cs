using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Testing
{
    internal sealed class WalkInLabWindow : EditorWindow
    {
        [SerializeField] LabOptions options = new();
        Vector2 scroll;
        string problem;

        [MenuItem("Coral Bay Next/Tests/Walk In Lab")]
        static void Open() => GetWindow<WalkInLabWindow>("Walk In Lab");

        void OnInspectorUpdate() => Repaint();
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                options.scenario = (LabCase)EditorGUILayout.EnumPopup("测试场景", options.scenario);
                if (options.scenario != LabCase.Observe)
                {
                    if (options.scenario == LabCase.PlayerFacility || options.scenario == LabCase.PlayerThrow)
                        options.automaticPlayerInput = EditorGUILayout.Toggle("自动操作玩家", options.automaticPlayerInput);
                    options.station = EditorGUILayout.TextField("站点名称", options.station);
                    EditorGUILayout.HelpBox("场景 Stations 下的名称，例如 Ball、TableBall、Lounger、Swing、Hammock、Slide、Ring、Float。", MessageType.None);
                }
                options.residents = EditorGUILayout.IntSlider("居民数", options.residents, 0, 4);
                if (options.residents > 0)
                    options.firstResidentAge = (LabAge)EditorGUILayout.EnumPopup("第一名居民年龄", options.firstResidentAge);
                options.seed = EditorGUILayout.IntField("随机种子", options.seed);
                options.hour = EditorGUILayout.Slider("岛上时间", options.hour, 0, 23.99f);
                options.speed = EditorGUILayout.Slider("模拟速度", options.speed, .25f, 4f);
                if (options.scenario != LabCase.Observe)
                {
                    options.timeout = EditorGUILayout.Slider("超时（模拟秒）", options.timeout, 5, 300);
                    options.stopOnResult = EditorGUILayout.Toggle("结束时退出 Play", options.stopOnResult);
                }
                if (GUILayout.Button("启动测试"))
                {
                    try { WalkInLab.Run(options); problem = null; }
                    catch (System.Exception e) { problem = e.Message; }
                }
            }
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Error);
            if (EditorApplication.isPlaying && GUILayout.Button("停止测试")) WalkInLab.Stop();
            var report = JsonUtility.FromJson<LabReport>(WalkInLab.Status());
            if (!string.IsNullOrEmpty(report?.status))
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField($"{report.status}    {report.seconds:F1} s", EditorStyles.boldLabel);
                if (!string.IsNullOrEmpty(report.message)) EditorGUILayout.HelpBox(report.message, report.status == "Failed" ? MessageType.Error : MessageType.Info);
                foreach (var actor in report.residents ?? System.Array.Empty<string>()) EditorGUILayout.LabelField(actor, EditorStyles.wordWrappedLabel);
                if (report.events != null) foreach (var entry in report.events) EditorGUILayout.LabelField(entry, EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
