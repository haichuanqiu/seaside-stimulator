using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralConstruction.Core;
using CoralConstruction.Scene;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoralItemWorkshop.Editor {
 public sealed class ItemWorkshop : EditorWindow {
  const string ScenePath="Assets/IslandNavigation/CoralItemWorkshop/ItemWorkshop.unity";
  const string DefaultCatalog="Assets/IslandNavigation/CoralConstruction/Content/ConstructionCatalog.asset";
  const string Destination="Assets/IslandNavigation/CoralConstruction/Content/Items";
  [SerializeField] ConstructionCatalog catalog; [SerializeField] ConstructionItem item, candidate, member; [SerializeField] GameObject working, source; [SerializeField] Transform entrance;
  [SerializeField] string label="新物品",tags="",status="打开工作室后，选择新建或载入现有 Item。";
  [SerializeField] NodeKind kind=NodeKind.Object; Vector2 scroll;
  static readonly NodeKind[] Kinds={NodeKind.Object,NodeKind.Group,NodeKind.House,NodeKind.Path};
  static readonly string[] KindLabels={"物品","普通组合","特殊组合：房屋","特殊组合：路径"};
  [MenuItem("Tools/Coral Construction/物品工作室")]
  public static void ShowWindow(){var w=GetWindow<ItemWorkshop>("物品工作室");w.minSize=new Vector2(340,450);w.Show();}
  [MenuItem("Tools/Coral Construction/打开物品工作室场景")]
  public static void OpenWorkshop(){
   if(EditorApplication.isPlayingOrWillChangePlaymode){EditorUtility.DisplayDialog("物品工作室","请先退出 Play 模式。","确定");return;}
   if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)){EditorUtility.DisplayDialog("物品工作室","找不到工作室场景："+ScenePath,"确定");return;}
   if(SceneManager.GetActiveScene().path!=ScenePath && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
   if(SceneManager.GetActiveScene().path!=ScenePath)EditorSceneManager.OpenScene(ScenePath);
   ShowWindow();
  }
  void OnEnable(){if(!catalog)catalog=AssetDatabase.LoadAssetAtPath<ConstructionCatalog>(DefaultCatalog);Undo.undoRedoPerformed+=OnUndo;}
  void OnDisable(){Undo.undoRedoPerformed-=OnUndo;}
  void OnUndo(){Repaint();}
  void OnGUI(){
   scroll=EditorGUILayout.BeginScrollView(scroll);EditorGUILayout.LabelField("珊瑚湾 · 物品工作室",EditorStyles.boldLabel);
   EditorGUILayout.HelpBox("在 Unity 编辑模式下工作。使用场景视图与层级编辑工作副本，保存后更新物品目录及游戏使用的 Prefab。",MessageType.Info);
   if(SceneManager.GetActiveScene().path!=ScenePath){if(GUILayout.Button("打开工作室场景",GUILayout.Height(30)))OpenWorkshop();EditorGUILayout.EndScrollView();return;}
   if(EditorApplication.isPlayingOrWillChangePlaymode){EditorGUILayout.HelpBox("请退出 Play 模式后编辑。",MessageType.Warning);EditorGUILayout.EndScrollView();return;}
   catalog=(ConstructionCatalog)EditorGUILayout.ObjectField("游戏物品目录",catalog,typeof(ConstructionCatalog),false);
   EditorGUILayout.Space();EditorGUILayout.LabelField("1 · 打开或新建",EditorStyles.boldLabel);
   if(catalog){var available=catalog.Items.Where(x=>x).ToArray();var labels=new List<string>{"从目录中选择…"};labels.AddRange(available.Select(x=>x.DisplayName));int current=Array.IndexOf(available,candidate)+1;int next=EditorGUILayout.Popup("目录列表",Mathf.Max(0,current),labels.ToArray());if(next>0)candidate=available[next-1];else if(current>0)candidate=null;}
   candidate=(ConstructionItem)EditorGUILayout.ObjectField("已有 Item",candidate,typeof(ConstructionItem),false);
   using(new EditorGUILayout.HorizontalScope()){
    using(new EditorGUI.DisabledScope(!candidate)){if(GUILayout.Button("载入此 Item"))LoadItem();}
    if(GUILayout.Button("新建空 Item"))NewItem();
   }
   if(!working){EditorGUILayout.HelpBox(status,MessageType.None);EditorGUILayout.EndScrollView();return;}
   EditorGUILayout.Space();EditorGUILayout.LabelField("2 · 物品信息",EditorStyles.boldLabel);
   label=EditorGUILayout.TextField("显示名称",label);int selected=Array.IndexOf(Kinds,kind);kind=Kinds[EditorGUILayout.Popup("类型",Mathf.Max(0,selected),KindLabels)];tags=EditorGUILayout.TextField(new GUIContent("标签","多个标签用逗号分隔"),tags);
   EditorGUILayout.LabelField("稳定 ID",item?item.Id:"保存时自动创建",EditorStyles.miniLabel);
   EditorGUILayout.Space();EditorGUILayout.LabelField("3 · 编辑内容",EditorStyles.boldLabel);
   EditorGUILayout.HelpBox("在 Hierarchy 展开工作副本，用 Scene 工具移动、旋转和缩放子物体；可拖入模型或 Prefab。普通组合和特殊组合都由子物体构成。",MessageType.None);
   using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("选中工作副本"))Selection.activeGameObject=working;if(GUILayout.Button("聚焦视图")){Selection.activeGameObject=working;SceneView.lastActiveSceneView?.FrameSelected();}}
   if(kind==NodeKind.Group){member=(ConstructionItem)EditorGUILayout.ObjectField("添加已有 Item",member,typeof(ConstructionItem),false);using(new EditorGUI.DisabledScope(!member)){if(GUILayout.Button("添加物品或组合"))AddMember();}if(GUILayout.Button("添加空组合"))AddEmpty();EditorGUILayout.HelpBox("普通组合只能由已登记的 Item 和空组合构成。放下后会复制成员布局，但每个物品继续引用自己的 Prefab。",MessageType.Info);}
   else {source=(GameObject)EditorGUILayout.ObjectField("添加 Prefab / 模型",source,typeof(GameObject),false);using(new EditorGUI.DisabledScope(!source || !EditorUtility.IsPersistent(source))){if(GUILayout.Button("添加到工作副本"))AddSource();}using(new EditorGUILayout.HorizontalScope()){if(GUILayout.Button("添加空组合"))AddEmpty();if(GUILayout.Button("添加立方体占位"))AddCube();}}
   if(kind==NodeKind.House){
    EditorGUILayout.Space();EditorGUILayout.LabelField("房屋入口（可选）",EditorStyles.boldLabel);
    entrance=(Transform)EditorGUILayout.ObjectField("入口吸附点",entrance,typeof(Transform),true);
    EditorGUILayout.LabelField("蓝色 Z 轴朝向进入栈道的方向。",EditorStyles.wordWrappedMiniLabel);
    if(GUILayout.Button("新建并选中入口点"))CreateEntrance();
   }
   EditorGUILayout.Space();EditorGUILayout.LabelField("4 · 发布到游戏目录",EditorStyles.boldLabel);
   using(new EditorGUI.DisabledScope(!catalog)){if(GUILayout.Button(item?"保存修改":"创建 Item 并加入目录",GUILayout.Height(36)))Save();}
   if(GUILayout.Button("丢弃工作副本"))DiscardPrompt();
   EditorGUILayout.HelpBox(status,MessageType.None);EditorGUILayout.EndScrollView();
  }
  bool ConfirmDiscard(){return !working || EditorUtility.DisplayDialog("替换工作副本","当前工作副本及未保存的场景修改会丢失，继续吗？","继续","取消");}
  void NewItem(){if(!ConfirmDiscard())return;ClearWorking();item=null;label="新物品";tags="";kind=NodeKind.Object;working=new GameObject("[物品工作副本] 新物品");working.hideFlags=HideFlags.DontSaveInEditor;Undo.RegisterCreatedObjectUndo(working,"新建物品工作副本");Selection.activeGameObject=working;status="请添加模型或子物体，然后保存。";}
  void LoadItem(){if(!candidate || !ConfirmDiscard())return;bool legacyGroup=candidate.Kind==NodeKind.Group && !candidate.GroupTemplate && candidate.Prefab;if(!legacyGroup)candidate.Validate();ClearWorking();item=candidate;if(item.Kind==NodeKind.Group && !legacyGroup){working=new GameObject();PopulateGroup(item.GroupTemplate,working.transform,new HashSet<ConstructionGroupTemplate>());}else{working=(GameObject)PrefabUtility.InstantiatePrefab(item.Prefab,SceneManager.GetActiveScene());if(!working){status="无法实例化 Prefab。";return;}PrefabUtility.UnpackPrefabInstance(working,PrefabUnpackMode.OutermostRoot,InteractionMode.AutomatedAction);}working.name="[物品工作副本] "+item.DisplayName;working.hideFlags=HideFlags.DontSaveInEditor;label=item.DisplayName;kind=item.Kind;tags=string.Join(", ",item.Tags);var house=working.GetComponent<HouseEntrance>();entrance=house?house.Anchor:null;Undo.RegisterCreatedObjectUndo(working,"载入物品工作副本");Selection.activeGameObject=working;status=legacyGroup?"旧组合需要将内部模型替换为已登记 Item，保存后转换为组合模板。原 Prefab 会保留。":"修改只影响工作副本，点击保存后才更新游戏资源。";}
  void AddSource(){
   if(!working || !source || !EditorUtility.IsPersistent(source))return;var sourcePath=AssetDatabase.GetAssetPath(source);var destination=item && item.Prefab?AssetDatabase.GetAssetPath(item.Prefab):null;
   if(!string.IsNullOrEmpty(destination) && AssetDatabase.GetDependencies(sourcePath,true).Contains(destination)){status="不能把物品自身或依赖它的 Prefab 加入自身。";return;}
   var go=PrefabUtility.InstantiatePrefab(source,working.transform) as GameObject;if(!go){status="无法添加该资源，请使用 Prefab 或模型。";return;}Undo.RegisterCreatedObjectUndo(go,"添加物品内容");Selection.activeGameObject=go;status="已添加到工作副本。";
  }
  void AddEmpty(){if(!working)return;var go=new GameObject("组合");go.transform.SetParent(working.transform,false);Undo.RegisterCreatedObjectUndo(go,"添加组合");Selection.activeGameObject=go;}
  void AddCube(){if(!working)return;var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="占位方块";go.transform.SetParent(working.transform,false);Undo.RegisterCreatedObjectUndo(go,"添加占位方块");Selection.activeGameObject=go;}
  void AddMember(){
   if(!working || !member)return;try{member.Validate();if(!catalog || !catalog.TryGetItem(member.Id,out var registered) || registered!=member)throw new InvalidOperationException("请先把物品加入当前目录。");GameObject go;if(member.Kind==NodeKind.Group){go=new GameObject(member.DisplayName);go.transform.SetParent(working.transform,false);PopulateGroup(member.GroupTemplate,go.transform,new HashSet<ConstructionGroupTemplate>());}else go=(GameObject)PrefabUtility.InstantiatePrefab(member.Prefab,working.transform);if(!go)throw new InvalidOperationException("无法添加物品。");Undo.RegisterCreatedObjectUndo(go,"添加组合成员");Selection.activeGameObject=go;}catch(Exception e){status=e.Message;}
  }
  void PopulateGroup(ConstructionGroupTemplate template,Transform parent,HashSet<ConstructionGroupTemplate> stack){
   if(!template || !stack.Add(template))throw new InvalidOperationException("组合模板缺失或循环引用。");try{var parts=template.Parts;var visited=new HashSet<string>(StringComparer.Ordinal);void AddChildren(string parentId,Transform parentTransform){foreach(var part in parts.Where(x=>x!=null && (x.parentId??"")==parentId)){if(string.IsNullOrEmpty(part.id) || !visited.Add(part.id))throw new InvalidOperationException("组合成员 ID 无效。");GameObject go;if(!part.item)go=new GameObject(part.name);else if(part.item.Kind==NodeKind.Group){go=new GameObject(part.item.DisplayName);PopulateGroup(part.item.GroupTemplate,go.transform,stack);}else {go=(GameObject)PrefabUtility.InstantiatePrefab(part.item.Prefab);if(!go)throw new InvalidOperationException("组合成员 Prefab 缺失。");}go.transform.SetParent(parentTransform,false);go.transform.localPosition=part.position;go.transform.localRotation=part.rotation;go.transform.localScale=part.scale;if(!part.item)AddChildren(part.id,go.transform);}}AddChildren("",parent);if(visited.Count!=parts.Count)throw new InvalidOperationException("组合成员层级无效。");}finally{stack.Remove(template);}
  }
  void CreateEntrance(){if(!working)return;var go=new GameObject("房屋入口点");go.transform.SetParent(working.transform,false);Undo.RegisterCreatedObjectUndo(go,"添加入口点");entrance=go.transform;Selection.activeGameObject=go;Tools.current=Tool.Move;}
  void DiscardPrompt(){if(!ConfirmDiscard())return;ClearWorking();item=null;status="工作副本已丢弃。";}
  void ClearWorking(){if(working)DestroyImmediate(working);working=null;entrance=null;}
  void SaveGroup(){
   if(working.GetComponents<Component>().Any(c=>c && !(c is Transform)))throw new InvalidOperationException("普通组合根节点只能是标签，请把物品作为成员添加。");
   var parts=new List<ConstructionGroupTemplate.Part>();
   void Collect(Transform parent,string parentId){foreach(Transform child in parent){
    string id=Guid.NewGuid().ToString("N");ConstructionItem found=null;
    if(PrefabUtility.IsAnyPrefabInstanceRoot(child.gameObject)){
     var prefab=PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject);var matches=catalog.Items.Where(x=>x && x.Kind!=NodeKind.Group && x.Prefab==prefab).ToArray();
     if(matches.Length!=1)throw new InvalidOperationException("组合成员必须对应目录中唯一的 Item："+child.name);found=matches[0];
     if(PrefabUtility.GetAddedComponents(child.gameObject).Count>0 || PrefabUtility.GetRemovedComponents(child.gameObject).Count>0 || PrefabUtility.GetAddedGameObjects(child.gameObject).Count>0 || PrefabUtility.GetRemovedGameObjects(child.gameObject).Count>0)throw new InvalidOperationException("普通组合不能修改成员内部结构；请单独编辑物品 Prefab："+child.name);
     var changes=PrefabUtility.GetPropertyModifications(child.gameObject);if(changes!=null)foreach(var change in changes){var property=change.propertyPath??"";bool placement=change.target==prefab.transform && (property.StartsWith("m_LocalPosition.",StringComparison.Ordinal) || property.StartsWith("m_LocalRotation.",StringComparison.Ordinal) || property.StartsWith("m_LocalScale.",StringComparison.Ordinal) || property.StartsWith("m_LocalEulerAnglesHint.",StringComparison.Ordinal) || property=="m_RootOrder");if(!placement)throw new InvalidOperationException("普通组合只能修改成员的整体位置、旋转和缩放；请单独编辑物品 Prefab："+child.name);}
    }else if(child.GetComponents<Component>().Any(c=>c && !(c is Transform)))throw new InvalidOperationException("普通层级不能直接包含模型或脚本，请先把它保存为 Item："+child.name);
    parts.Add(new ConstructionGroupTemplate.Part{id=id,parentId=parentId,name=child.name,item=found,position=child.localPosition,rotation=child.localRotation,scale=child.localScale});if(!found)Collect(child,id);
   }}
   Collect(working.transform,"");EnsureFolder(Destination);bool creating=!item;bool newTemplate=creating || !item.GroupTemplate;var template=newTemplate?CreateInstance<ConstructionGroupTemplate>():item.GroupTemplate;
   if(newTemplate)AssetDatabase.CreateAsset(template,AssetDatabase.GenerateUniqueAssetPath(Destination+"/GroupTemplate.asset"));
   Undo.RecordObject(template,"保存组合模板");var data=new SerializedObject(template);var values=data.FindProperty("parts");values.arraySize=parts.Count;
   for(int i=0;i<parts.Count;i++){var v=values.GetArrayElementAtIndex(i);var p=parts[i];v.FindPropertyRelative("id").stringValue=p.id;v.FindPropertyRelative("parentId").stringValue=p.parentId;v.FindPropertyRelative("name").stringValue=p.name;v.FindPropertyRelative("item").objectReferenceValue=p.item;v.FindPropertyRelative("position").vector3Value=p.position;v.FindPropertyRelative("rotation").quaternionValue=p.rotation;v.FindPropertyRelative("scale").vector3Value=p.scale;}
   data.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(template);
   if(creating){item=CreateInstance<ConstructionItem>();var init=new SerializedObject(item);init.FindProperty("id").stringValue="item-"+Guid.NewGuid().ToString("N");init.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(Destination+"/Group.asset"));}
   Undo.RecordObject(item,"保存组合信息");var so=new SerializedObject(item);so.FindProperty("displayName").stringValue=label.Trim();so.FindProperty("kind").enumValueIndex=(int)NodeKind.Group;so.FindProperty("prefab").objectReferenceValue=null;so.FindProperty("groupTemplate").objectReferenceValue=template;
   var parsed=tags.Split(new[]{',','，'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var tagProperty=so.FindProperty("tags");tagProperty.arraySize=parsed.Length;for(int i=0;i<parsed.Length;i++)tagProperty.GetArrayElementAtIndex(i).stringValue=parsed[i];so.ApplyModifiedPropertiesWithoutUndo();item.Validate();EditorUtility.SetDirty(item);
   var c=new SerializedObject(catalog);var items=c.FindProperty("items");bool present=false;for(int i=0;i<items.arraySize;i++)if(items.GetArrayElementAtIndex(i).objectReferenceValue==item)present=true;if(!present){Undo.RecordObject(catalog,"加入组合目录");items.InsertArrayElementAtIndex(items.arraySize);items.GetArrayElementAtIndex(items.arraySize-1).objectReferenceValue=item;c.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(catalog);}
   AssetDatabase.SaveAssetIfDirty(template);AssetDatabase.SaveAssetIfDirty(item);AssetDatabase.SaveAssetIfDirty(catalog);working.name="[组合工作副本] "+label.Trim();status="组合模板已保存。已放置的组合不会随模板改变。";
  }
  void Save(){
   if(!working || !catalog)return;
   try{
    if(string.IsNullOrWhiteSpace(label))throw new InvalidOperationException("请填写显示名称。");
    if(entrance && (!entrance.IsChildOf(working.transform) || entrance==working.transform))throw new InvalidOperationException("入口点必须是工作副本内部的子物体。");
    if(kind!=NodeKind.House && entrance)throw new InvalidOperationException("只有房屋可以登记入口。请清空入口或选择房屋类型。");
    if(item && (item.Kind==NodeKind.Group)!=(kind==NodeKind.Group))throw new InvalidOperationException("已有物品不能直接切换为普通组合或从普通组合切换；请新建一个 Item。");
    if(item){if(!(item.Kind==NodeKind.Group && !item.GroupTemplate && item.Prefab))item.Validate();foreach(var existing in catalog.Items)if(existing && existing!=item && existing.Id==item.Id)throw new InvalidOperationException("目录中已有相同 ID："+item.Id);}
    if(kind==NodeKind.Group){SaveGroup();return;}
    foreach(var script in working.GetComponentsInChildren<MonoBehaviour>(true))if(script && (script.GetType().Namespace=="Seaside" || (script.GetType().Namespace??"").StartsWith("CoralBay.Building",StringComparison.Ordinal)))throw new InvalidOperationException("内容含旧建造脚本："+script.GetType().Name+"。请先移除。");
    var house=working.GetComponent<HouseEntrance>();if(kind==NodeKind.House && entrance){if(!house)house=Undo.AddComponent<HouseEntrance>(working);var h=new SerializedObject(house);h.FindProperty("entrance").objectReferenceValue=entrance;h.ApplyModifiedPropertiesWithoutUndo();}else if(house)Undo.DestroyObjectImmediate(house);
    EnsureFolder(Destination);bool creating=!item;var prefabPath=creating?AssetDatabase.GenerateUniqueAssetPath(Destination+"/Item.prefab"):AssetDatabase.GetAssetPath(item.Prefab);
    if(string.IsNullOrEmpty(prefabPath) || !prefabPath.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("现有 Item 没有可编辑的 Prefab。");
    var flags=working.hideFlags;string oldName=working.name;GameObject prefab;
    try{working.hideFlags=HideFlags.None;working.name=label.Trim();prefab=PrefabUtility.SaveAsPrefabAsset(working,prefabPath);}finally{working.hideFlags=flags;working.name=oldName;}
    if(!prefab)throw new InvalidOperationException("Prefab 保存失败。");
    if(creating){item=CreateInstance<ConstructionItem>();var init=new SerializedObject(item);init.FindProperty("id").stringValue="item-"+Guid.NewGuid().ToString("N");init.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.CreateAsset(item,AssetDatabase.GenerateUniqueAssetPath(Destination+"/Item.asset"));}
    Undo.RecordObject(item,"保存物品信息");var serialized=new SerializedObject(item);serialized.FindProperty("displayName").stringValue=label.Trim();serialized.FindProperty("kind").enumValueIndex=(int)kind;serialized.FindProperty("prefab").objectReferenceValue=prefab;
    var parsed=tags.Split(new[]{',','，'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();var prop=serialized.FindProperty("tags");prop.arraySize=parsed.Length;for(int i=0;i<parsed.Length;i++)prop.GetArrayElementAtIndex(i).stringValue=parsed[i];serialized.ApplyModifiedPropertiesWithoutUndo();item.Validate();EditorUtility.SetDirty(item);
    var catalogObject=new SerializedObject(catalog);var entries=catalogObject.FindProperty("items");bool found=false;for(int i=0;i<entries.arraySize;i++){var other=entries.GetArrayElementAtIndex(i).objectReferenceValue as ConstructionItem;if(other==item)found=true;else if(other && other.Id==item.Id)throw new InvalidOperationException("目录中已有相同 ID："+item.Id);}
    if(!found){Undo.RecordObject(catalog,"加入物品目录");entries.InsertArrayElementAtIndex(entries.arraySize);entries.GetArrayElementAtIndex(entries.arraySize-1).objectReferenceValue=item;catalogObject.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(catalog);}
    AssetDatabase.SaveAssetIfDirty(item);AssetDatabase.SaveAssetIfDirty(catalog);working.name="[物品工作副本] "+label.Trim();status="保存完成。游戏下次重建场景时会读取这个 Item 的最新 Prefab。";
   }catch(Exception error){status="保存失败："+error.Message;Debug.LogException(error);}
  }
  static void EnsureFolder(string path){var parts=path.Split('/');string current=parts[0];for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,parts[i]);current=next;}}
 }
}
