using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CoralBayNext.Editor
{
    public sealed class SeabedMeadowBrush : EditorWindow
    {
        static readonly string[] Islands={"月牙岛","邮戳小岛","荧光岛"};
        static readonly string[] Prefabs={"CrescentEnvironment","PostmarkEnvironment","FireflyCoveEnvironment"};
        static readonly string[] Brushes={"绿藻","海葵＋粉藻","擦除"};
        [SerializeField] IslandReefGardens canvas;
        [SerializeField] float radius=6, strength=.82f, feather=.65f;
        [SerializeField] int island;
        [SerializeField] IslandReefGardens.MeadowBrush brush;
        static readonly IslandReefGardens.MeadowBrush[] Modes={
            IslandReefGardens.MeadowBrush.Green, IslandReefGardens.MeadowBrush.Anemone, IslandReefGardens.MeadowBrush.Erase
        };
        bool painting, pending, hasPrevious;
        int control;
        Vector3 previous;
        double nextPreview;
        Transform newWater;

        [MenuItem("Tools/Coral Bay Next/海床草甸笔刷")]
        static void Open()=>GetWindow<SeabedMeadowBrush>("海床笔刷");

        void OnEnable()
        {
            SceneView.duringSceneGui+=SceneGui;
            Undo.undoRedoPerformed+=UndoPaint;
            Selection.selectionChanged+=UseSelection;
            PrefabStage.prefabStageOpened+=UseStage;
            UseSelection();
        }

        void OnDisable()
        {
            FinishStroke();
            SceneView.duringSceneGui-=SceneGui;
            Undo.undoRedoPerformed-=UndoPaint;
            Selection.selectionChanged-=UseSelection;
            PrefabStage.prefabStageOpened-=UseStage;
        }

        void UseStage(PrefabStage stage)
        {
            FinishStroke();
            canvas=stage.prefabContentsRoot.GetComponentInChildren<IslandReefGardens>();
            canvas?.RebuildMeadow();
            Repaint();
        }

        void UseSelection()
        {
            var selected=Selection.activeGameObject;
            var target=selected?selected.GetComponentInParent<IslandReefGardens>():null;
            if(!target || EditorUtility.IsPersistent(target) || target==canvas)return;
            FinishStroke();
            canvas=target;
            Repaint();
        }

        void UndoPaint()
        {
            if(canvas && canvas.gameObject.scene.IsValid())canvas.RebuildMeadow();
            SceneView.RepaintAll();
            Repaint();
        }

        void OnGUI()
        {
            using(new EditorGUILayout.HorizontalScope())
            {
                island=EditorGUILayout.Popup(island,Islands);
                using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    if(GUILayout.Button("打开岛屿画布"))
                        PrefabStageUtility.OpenPrefab("Assets/CoralBayNext/Prefabs/Environments/"+Prefabs[island]+".prefab");
            }
            var target=(IslandReefGardens)EditorGUILayout.ObjectField("画布",canvas,typeof(IslandReefGardens),true);
            if(target!=canvas){FinishStroke();canvas=target && !EditorUtility.IsPersistent(target)?target:null;}
            using(new EditorGUI.DisabledScope(!canvas || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(brush==IslandReefGardens.MeadowBrush.Pink)brush=IslandReefGardens.MeadowBrush.Anemone;
                brush=Modes[GUILayout.Toolbar(System.Array.IndexOf(Modes,brush),Brushes)];
                radius=EditorGUILayout.Slider("半径（米）",radius,.7f,28);
                strength=EditorGUILayout.Slider("浓度",strength,.15f,1);
                feather=EditorGUILayout.Slider("羽化",feather,.12f,.95f);
                using(new EditorGUILayout.HorizontalScope())
                {
                    using(new EditorGUI.DisabledScope(!canvas || !canvas.UsesShelfPreset))
                        if(GUILayout.Button("固定预设为可编辑笔迹"))
                            EditCanvas("固定海床草甸预设",()=>canvas.BakeShelfPreset());
                    if(GUILayout.Button("恢复地形预设"))
                        EditCanvas("恢复海床草甸预设",()=>canvas.ResetMeadow(true));
                    if(GUILayout.Button("清空草甸"))
                        EditCanvas("清空海床草甸",()=>canvas.ResetMeadow(false));
                }
            }
            if(canvas)EditorGUILayout.LabelField("已保存的笔迹采样",canvas.StrokeSamples.ToString());
            EditorGUILayout.HelpBox("在 Scene 视图拖动绘制。Shift 临时擦除，Alt 转动视图，Ctrl+Z 撤销整笔。底色、草丛、海葵和光点会一起更新。",MessageType.Info);
            EditorGUILayout.Space();
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                newWater=(Transform)EditorGUILayout.ObjectField("新岛水面（可自动识别）",newWater,typeof(Transform),true);
                if(GUILayout.Button("从所选海床生成新画布"))CreateFromSelection();
            }
        }

        void CreateFromSelection()
        {
            FinishStroke();
            var beds=Selection.gameObjects.SelectMany(go=>go.GetComponents<MeshCollider>())
                .Where(c=>!EditorUtility.IsPersistent(c)&&c.sharedMesh&&c.sharedMesh.isReadable).Distinct().ToArray();
            if(beds.Length==0)
            {
                ShowNotification(new GUIContent("先在层级面板选中有 MeshCollider 的海床，可多选。"));
                return;
            }
            var root=beds[0].GetComponentInParent<IslandEnvironmentManager>()?.transform;
            if(!root)root=beds[0].transform.root;
            if(beds.Any(b=>!b.transform.IsChildOf(root) && b.transform!=root))
            {
                ShowNotification(new GUIContent("请选同一座岛的海床。"));
                return;
            }
            var water=newWater;
            if(!water)
            {
                var ocean=root.GetComponentsInChildren<MonoBehaviour>(true)
                    .FirstOrDefault(c=>c && c.GetType().Name=="GoodWaterSurface");
                if(ocean)water=ocean.transform;
            }
            if(!water)
            {
                ShowNotification(new GUIContent("请指定水面的 Transform。"));
                return;
            }
            if(root.TryGetComponent<IslandReefGardens>(out var existing))
            {
                canvas=existing;
                Selection.activeGameObject=root.gameObject;
                ShowNotification(new GUIContent("这座岛已有海床画布，已切换到它。"));
                return;
            }
            var template=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/Environments/CrescentEnvironment.prefab")
                ?.GetComponent<IslandReefGardens>();
            if(!template)return;
            Vector2 min=Vector2.positiveInfinity,max=Vector2.negativeInfinity;
            float deepest = 0;
            foreach(var bed in beds)
                foreach(var vertex in bed.sharedMesh.vertices)
                {
                    var point=bed.transform.TransformPoint(vertex);
                    float depth=water.position.y-point.y;
                    if(depth<.5f || depth>20f)continue;
                    deepest=Mathf.Max(deepest,depth);
                    var local=root.InverseTransformPoint(point);
                    var xz=new Vector2(local.x,local.z);
                    min=Vector2.Min(min,xz);max=Vector2.Max(max,xz);
                }
            if(float.IsInfinity(min.x))
            {
                ShowNotification(new GUIContent("所选海床在水下 0.5–20 米内没有可识别的浅礁。"));
                return;
            }
            canvas=Undo.AddComponent<IslandReefGardens>(root.gameObject);
            var destination=new SerializedObject(canvas);
            var stock=new SerializedObject(template);
            foreach(string property in new[]{"formationMaterial","reefRocks","reefHeads","reefFans","reefFronds","fishSchools",
                "coralSamples","coral","shortGrass","shortPink","meadowGround",
                "greenGlow","pinkGlow","anemoneMaterial"})
                destination.CopyFromSerializedProperty(stock.FindProperty(property));
            destination.FindProperty("water").objectReferenceValue=water;
            destination.FindProperty("maximumDepth").floatValue=Mathf.Max(3f,deepest);
            var terrain=destination.FindProperty("seabed");
            terrain.arraySize=beds.Length;
            for(int i=0;i<beds.Length;i++)terrain.GetArrayElementAtIndex(i).objectReferenceValue=beds[i];
            var range=max-min;
            destination.FindProperty("shelfCenter").vector2Value=(min+max)*.5f;
            destination.FindProperty("shelfSize").vector2Value=range+Vector2.one*12f;
            destination.FindProperty("patches").intValue=Mathf.Clamp(Mathf.RoundToInt(range.x*range.y/1700f),5,28);
            destination.ApplyModifiedProperties();
            canvas.RefreshReefPreview();
            Selection.activeGameObject=root.gameObject;
            SaveCanvas();
        }

        void EditCanvas(string label,System.Action change)
        {
            FinishStroke();
            Undo.RegisterCompleteObjectUndo(canvas,label);
            change();
            SaveCanvas();
        }

        void SaveCanvas()
        {
            if(!canvas)return;
            EditorUtility.SetDirty(canvas);
            PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
            EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
            SceneView.RepaintAll();
        }

        void FinishStroke()
        {
            if(!painting)return;
            if(GUIUtility.hotControl==control)GUIUtility.hotControl=0;
            painting=false; hasPrevious=false;
            if(pending && canvas)canvas.RebuildMeadow();
            pending=false;
            SaveCanvas();
            Repaint();
        }

        void SceneGui(SceneView view)
        {
            if(!canvas || !canvas.isActiveAndEnabled || EditorApplication.isPlayingOrWillChangePlaymode)return;
            var e=Event.current;
            control=GUIUtility.GetControlID(FocusType.Passive);
            if(painting && (e.rawType==EventType.MouseUp || e.type==EventType.Ignore))
            {
                FinishStroke();
                if(e.type!=EventType.Ignore)e.Use();
                return;
            }
            if(e.alt){hasPrevious=false;return;}
            if(!canvas.TryPaintHit(HandleUtility.GUIPointToWorldRay(e.mousePosition),out var hit))
            {hasPrevious=false;return;}
            var mode=e.shift?IslandReefGardens.MeadowBrush.Erase:brush;
            if(e.type==EventType.Layout)HandleUtility.AddDefaultControl(control);
            if(e.type==EventType.MouseMove)view.Repaint();
            if(e.type==EventType.Repaint)
            {
                var color=mode==IslandReefGardens.MeadowBrush.Erase?new Color(1,.58f,.37f):
                    mode==IslandReefGardens.MeadowBrush.Green?new Color(.55f,.92f,.50f):new Color(1,.56f,.83f);
                using(new Handles.DrawingScope(color))
                {
                    Handles.DrawWireDisc(hit.point,hit.normal,radius);
                    Handles.DrawWireDisc(hit.point,hit.normal,radius*(1-feather));
                }
            }
            if(e.button!=0)return;
            if(e.type==EventType.MouseDown && HandleUtility.nearestControl==control)
            {
                Undo.RegisterCompleteObjectUndo(canvas,"海床草甸笔迹");
                GUIUtility.hotControl=control;
                painting=true;
                hasPrevious=false;
                nextPreview=0;
            }
            if(!painting || (e.type!=EventType.MouseDown && e.type!=EventType.MouseDrag))return;
            if(!hasPrevious)
            {
                canvas.PaintMeadow(hit.point,radius,strength,feather,mode);
                previous=hit.point;hasPrevious=true;pending=true;
            }
            else
            {
                float spacing=radius*.31f;
                while(Vector3.Distance(previous,hit.point)>=spacing)
                {
                    previous=Vector3.MoveTowards(previous,hit.point,spacing);
                    canvas.PaintMeadow(previous,radius,strength,feather,mode);
                    pending=true;
                }
            }
            if(pending && EditorApplication.timeSinceStartup>=nextPreview)
            {
                canvas.RebuildMeadow();
                pending=false;
                nextPreview=EditorApplication.timeSinceStartup+.22;
                view.Repaint();
            }
            e.Use();
        }
    }
}
