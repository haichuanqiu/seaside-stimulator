using GoodWater;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodWater.Editor
{
    public sealed class IslandMeadowBrush : EditorWindow
    {
        [SerializeField] float radius=1.4f, feather=.72f;
        [SerializeField] bool erase;
        IslandMeadowCanvas canvas;
        Vector3 previous;
        bool drawing, hasPrevious;
        int control;

        [MenuItem("Tools/GoodWater/草地笔刷")]
        static void Open() => GetWindow<IslandMeadowBrush>("草地笔刷");

        void OnEnable()
        {
            SceneView.duringSceneGui+=SceneGUI;
            EditorApplication.playModeStateChanged+=PlayState;
            SceneView.RepaintAll();
        }
        void OnDisable()
        {
            EndStroke();
            SceneView.duringSceneGui-=SceneGUI;
            EditorApplication.playModeStateChanged-=PlayState;
            SceneView.RepaintAll();
        }
        void PlayState(PlayModeStateChange state) => EndStroke();
        [InitializeOnLoadMethod]
        static void ListenForUndo() => Undo.undoRedoPerformed+=OnUndo;

        static void OnUndo()
        {
            foreach(var target in Object.FindObjectsByType<IslandMeadowCanvas>(FindObjectsSortMode.None))
                target.Reload();
            SceneView.RepaintAll();
        }
        void OnGUI()
        {
            erase=GUILayout.Toolbar(erase?1:0,new[]{"画草","擦草"})==1;
            radius=EditorGUILayout.Slider("半径（米）",radius,.2f,6);
            feather=EditorGUILayout.Slider("边缘羽化",feather,.05f,1);
            EditorGUILayout.HelpBox("在 IslandEnvironment goodwater 的 Scene 视图拖动左键。Shift 临时切换画／擦，Ctrl+Z 撤销一笔。关闭此窗口退出笔刷，保存场景保留修改。",MessageType.Info);
        }
        void EndStroke()
        {
            if(drawing && GUIUtility.hotControl==control) GUIUtility.hotControl=0;
            drawing=false; hasPrevious=false;
        }
        void SceneGUI(SceneView view)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/new water/IslandEnvironment goodwater.unity") return;
            if(!canvas) canvas=Object.FindFirstObjectByType<IslandMeadowCanvas>();
            if(!canvas || canvas.gameObject.scene!=scene) return;
            Event e=Event.current;
            control=GUIUtility.GetControlID(FocusType.Passive);
            if(drawing && (e.type==EventType.MouseUp || e.type==EventType.Ignore))
            { EndStroke(); if(e.type==EventType.MouseUp)e.Use(); return; }
            if(e.alt){hasPrevious=false;return;}
            if(!canvas.Hit(HandleUtility.GUIPointToWorldRay(e.mousePosition),out var hit))
            { hasPrevious=false;return; }
            var uv=canvas.UV(hit.point);
            if(uv.x<=0 || uv.x>=1 || uv.y<=0 || uv.y>=1) {hasPrevious=false;return;}
            bool remove=erase^e.shift;
            if(e.type==EventType.Layout) HandleUtility.AddDefaultControl(control);
            if(e.type==EventType.MouseMove) view.Repaint();
            if(e.type==EventType.Repaint)
            {
                using(new Handles.DrawingScope(remove?new Color(1,.45f,.31f):new Color(.58f,1,.31f)))
                {
                    Handles.DrawWireDisc(hit.point,hit.normal,radius);
                    Handles.DrawWireDisc(hit.point,hit.normal,radius*(1-feather));
                }
            }
            if(e.button!=0) return;
            if(e.type==EventType.MouseDown && HandleUtility.nearestControl==control)
            {
                Undo.IncrementCurrentGroup();
                Undo.RegisterCompleteObjectUndo(canvas,remove?"擦除草地":"绘制草地");
                GUIUtility.hotControl=control; drawing=true; hasPrevious=false;
                canvas.BeginStroke();
            }
            else if(e.type!=EventType.MouseDrag || !drawing) return;
            canvas.Stroke(hasPrevious?previous:hit.point,hit.point,radius,feather,remove);
            previous=hit.point; hasPrevious=true;
            EditorUtility.SetDirty(canvas);
            EditorSceneManager.MarkSceneDirty(scene);
            view.Repaint(); e.Use();
        }
    }
}
