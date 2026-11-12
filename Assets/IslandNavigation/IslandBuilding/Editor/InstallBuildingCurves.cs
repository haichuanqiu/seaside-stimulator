using System;
using System.Collections.Generic;
using System.Linq;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Building.Editor {
 public static class InstallBuildingCurves {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity", Folder="Assets/IslandNavigation/IslandBuilding/Prefabs/";
  static readonly Color Teal=new Color(.1f,.48f,.5f,1), Cream=new Color(.95f,.93f,.86f,.97f), Dark=new Color(.05f,.25f,.28f,1);
  [MenuItem("Tools/Coral Bay/Install Building Curves")]
  public static void Install() {
   var scene=SceneManager.GetSceneByPath(ScenePath);
   if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty) throw new InvalidOperationException("Stop Play mode, open and save IslandNavigation first");
   var editor=UnityEngine.Object.FindFirstObjectByType<BuildingEditor>(FindObjectsInactive.Include);
   if(!editor || editor.gameObject.scene!=scene)throw new InvalidOperationException("Building editor not found");
   var wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/Shared/Boardwalk Honey.mat");
   if(!wood)throw new InvalidOperationException("Boardwalk material not found");
   string matPath=Folder+"Curve Water.mat"; var water=AssetDatabase.LoadAssetAtPath<Material>(matPath);
   if(!water){var shader=Shader.Find("Universal Render Pipeline/Lit"); if(!shader)throw new InvalidOperationException("URP shader missing"); water=new Material(shader); water.SetColor("_BaseColor",new Color(.08f,.72f,.77f)); AssetDatabase.CreateAsset(water,matPath);}
   var walkway=CreatePrefab("boardwalk","曲线木栈道",false,wood);
   var slide=CreatePrefab("slide","曲线滑梯",true,water);
   var entries=new List<BuildingEditor.CatalogItem>(editor.catalog ?? Array.Empty<BuildingEditor.CatalogItem>());
   foreach(var e in new[]{new BuildingEditor.CatalogItem{kind="boardwalk",prefab=walkway},new BuildingEditor.CatalogItem{kind="slide",prefab=slide}}) if(!entries.Any(x=>x.kind==e.kind))entries.Add(e);
   editor.catalog=entries.ToArray();
   var catalog=editor.panel.transform.Find("Catalog"); ((RectTransform)catalog).sizeDelta=new Vector2(230,520);
   AddPalette(catalog,editor,"boardwalk","曲线木栈道",-354); AddPalette(catalog,editor,"slide","曲线滑梯",-414);
   var inspector=editor.panel.transform.Find("Inspector"); ((RectTransform)inspector).sizeDelta=new Vector2(245,453);
   var button=inspector.Find("Edit Curve"); if(!button)button=MakeButton(inspector,"Edit Curve",new Vector2(10,-397),new Vector2(217,43),"编辑路径",editor.StartCurveEdit).transform;
   editor.curveButton=button.GetComponent<Button>(); editor.curveButton.interactable=false;
   var tool=editor.curveTool; if(!tool){tool=editor.gameObject.AddComponent<BuildingCurveTool>(); editor.curveTool=tool; tool.editor=editor;}
   if(!tool.panel) {
    var p=Box(editor.panel.transform,"Curve Tools",new Vector2(1,1),new Vector2(-18,-558),new Vector2(245,290),Cream);tool.panel=p;
    tool.status=Label(Box(p.transform,"Status",new Vector2(0,1),new Vector2(10,-10),new Vector2(225,50),Color.clear).transform,"",15,Dark);
    string[] labels={"增加节点","删除节点","节点升高","节点降低","加宽","变窄"}; UnityAction[] actions={tool.AddPoint,tool.RemovePoint,tool.RaisePoint,tool.LowerPoint,tool.Wider,tool.Narrower};
    for(int i=0;i<labels.Length;i++)MakeButton(p.transform,"Action "+i,new Vector2(10+(i%2)*112,-68-(i/2)*50),new Vector2(105,42),labels[i],actions[i]);
    MakeButton(p.transform,"Done",new Vector2(10,-220),new Vector2(217,42),"完成路径编辑",tool.End);
    p.SetActive(false);
   }
   EditorUtility.SetDirty(editor);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
  static GameObject CreatePrefab(string kind,string label,bool slide,Material material) {
   string path=Folder+kind+".prefab"; var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path); if(prefab)return prefab;
   var obj=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider));obj.GetComponent<MeshRenderer>().sharedMaterial=material;
   var item=obj.AddComponent<BuildingItem>(); item.kind=kind;
   var curve=obj.AddComponent<BuildingCurve>();curve.isSlide=slide;curve.data.width=slide?1.5f:2.5f;curve.data.points=slide?new List<Vector3>{new Vector3(0,3,0),new Vector3(0,0,6)}:new List<Vector3>{new Vector3(0,0,-3),new Vector3(0,0,3)};
   if(slide){var adapter=obj.AddComponent<CurveSlideAdapter>();adapter.curve=curve;}
   prefab=PrefabUtility.SaveAsPrefabAsset(obj,path);UnityEngine.Object.DestroyImmediate(obj);return prefab;
  }
  static void AddPalette(Transform parent,BuildingEditor editor,string kind,string name,float y){
   if(parent.Find(kind))return;var go=Box(parent,kind,new Vector2(0,1),new Vector2(12,y),new Vector2(206,49),Teal);Label(go.transform,name,17,Color.white);
   var p=go.AddComponent<BuildingPaletteItem>();p.editor=editor;p.kind=kind;var b=go.AddComponent<Button>();b.targetGraphic=go.GetComponent<Image>();UnityEventTools.AddPersistentListener(b.onClick,p.Click);
  }
  static GameObject Box(Transform parent,string name,Vector2 anchor,Vector2 position,Vector2 size,Color color){var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=position;r.sizeDelta=size;go.GetComponent<Image>().color=color;return go;}
  static Text Label(Transform parent,string value,int size,Color color){var go=new GameObject("Text",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(5,2);r.offsetMax=new Vector2(-5,-2);var t=go.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=value;t.fontSize=size;t.color=color;t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;return t;}
  static Button MakeButton(Transform parent,string name,Vector2 pos,Vector2 size,string text,UnityAction action){var go=Box(parent,name,new Vector2(0,1),pos,size,Teal);Label(go.transform,text,15,Color.white);var b=go.AddComponent<Button>();b.targetGraphic=go.GetComponent<Image>();UnityEventTools.AddPersistentListener(b.onClick,action);return b;}
 }
}
