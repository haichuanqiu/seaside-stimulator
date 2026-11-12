using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEngine;

namespace CoralBay.Building.Editor {
 // One-time import. The saved prefab contains only the independent building data.
 public static class ConvertOriginalCurves {
  const string Layout="Assets/IslandNavigation/Art/SavedIslandLayout.prefab";
  const string Boardwalk="Assets/IslandNavigation/IslandBuilding/Prefabs/boardwalk.prefab", Slide="Assets/IslandNavigation/IslandBuilding/Prefabs/slide.prefab";
  [Serializable] sealed class SourceDocument { public Group root; }
  [Serializable] sealed class Group { public Group[] groups; public Item[] items; }
  [Serializable] sealed class Item { public string uid; public int kind; public Vector3 position; public float rotation,scale,heightScale,pathWidth; public Vector2 planarScale; public Key[] bezierKeys; public Controller[] controllerData; }
  [Serializable] sealed class Controller { public string id,json; }
  [Serializable] sealed class CurveState { public Key[] keys; public float width; public string branchParent; public int branchSegment,branchSide; public float branchT; }
  [Serializable] sealed class Key { public Vector3 position; public Binding binding; }
  [Serializable] sealed class Binding { public bool active; public string target,type; public int side; }
  [MenuItem("Tools/Coral Bay/Convert Original Curves")]
  public static void Convert() {
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play mode first");
   string source=Path.Combine(Application.persistentDataPath,"seaside-layout.json");
   if(!File.Exists(source))throw new FileNotFoundException("Original layout not found",source);
   var document=JsonUtility.FromJson<SourceDocument>(File.ReadAllText(source));if(document?.root==null)throw new InvalidDataException("Invalid original layout");
   var records=new List<Item>();Collect(document.root,records);
   var curves=records.Where(x=>x!=null && (x.kind==4 || x.kind==2)).ToArray();
   if(curves.Count(x=>x.kind==4)!=7 || curves.Count(x=>x.kind==2)!=1 || curves.Any(x=>string.IsNullOrEmpty(x.uid))) throw new InvalidDataException("Original layout does not match the seven boardwalks and one slide in the island prefab");
   var wood=AssetDatabase.LoadAssetAtPath<GameObject>(Boardwalk);var slide=AssetDatabase.LoadAssetAtPath<GameObject>(Slide);if(!wood||!slide)throw new InvalidOperationException("Independent curve prefabs not found");
   ConfigureSlide(slide);
   var root=PrefabUtility.LoadPrefabContents(Layout);
   try {
    var oldBoards=root.transform.Cast<Transform>().Where(t=>t.name=="贝塞尔木栈道").ToArray();
    var oldSlides=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="贝塞尔水滑梯").ToArray();
    var oldPaths=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="WalkIn Slide Path").ToArray();
    if(oldBoards.Length!=7 || oldSlides.Length!=1 || oldPaths.Length!=1)throw new InvalidOperationException("Island layout does not match the expected baked curves, or was already converted");
    var houses=root.GetComponentsInChildren<BuildingItem>(true);if(!houses.Any(h=>h.id=="original-house-05"))throw new InvalidOperationException("Slide house not found");
    var created=new Dictionary<string,BuildingCurve>();
    foreach(var sourceItem in curves) {
     var state=ReadState(sourceItem);var keys=state?.keys ?? sourceItem.bezierKeys;
     if(keys==null || keys.Length<2 || keys.Length>32)throw new InvalidDataException("Invalid control points: "+sourceItem.uid);
     var obj=UnityEngine.Object.Instantiate(sourceItem.kind==4?wood:slide);obj.name=sourceItem.kind==2?"水滑梯":sourceItem.uid=="demo-boardwalk-main"?"海上栈道主路":"海上栈道支路";
     obj.transform.SetParent(root.transform,false);obj.transform.SetPositionAndRotation(sourceItem.position,Quaternion.Euler(0,sourceItem.rotation,0));
     float scale=sourceItem.scale>0?sourceItem.scale:1;float sx=sourceItem.planarScale.x>0?sourceItem.planarScale.x:1,sz=sourceItem.planarScale.y>0?sourceItem.planarScale.y:1,sy=sourceItem.heightScale>0?sourceItem.heightScale:1;obj.transform.localScale=new Vector3(sx,sy,sz)*scale;
     var item=obj.GetComponent<BuildingItem>();item.id="original-curve-"+sourceItem.uid;item.kind=sourceItem.kind==4?"boardwalk":"slide";item.initiallyInLayout=true;item.ownerId=sourceItem.kind==2?"original-house-05":"";item.level=BuildingLevel.Outdoor;
     var curve=obj.GetComponent<BuildingCurve>();curve.data=new BuildingCurve.Data{points=keys.Select(k=>k.position).ToList(),width=state!=null && state.width>0?state.width:sourceItem.pathWidth,surfaceOffset=.27f};
     created.Add(sourceItem.uid,curve);
    }
    foreach(var sourceItem in curves.Where(x=>x.kind==4)) {
     var state=ReadState(sourceItem);var keys=state?.keys ?? sourceItem.bezierKeys;var binding=keys[0].binding;
     string parent=state!=null && !string.IsNullOrEmpty(state.branchParent)?state.branchParent:binding!=null && binding.active && binding.type=="edge"?binding.target:null;
     if(string.IsNullOrEmpty(parent) || !created.TryGetValue(parent,out var parentCurve))continue;
     var child=created[sourceItem.uid];int side=binding!=null && binding.side!=0?binding.side:state!=null && state.branchSide!=0?state.branchSide:1;
     var target=child.WorldPoint(0);float t=NearestAnchor(parentCurve,target,side);var anchor=BuildingEditor.CurveAnchor(parentCurve,t,side);
     child.data.parentId="original-curve-"+parent;child.data.parentSide=side;child.data.parentT=t;child.data.parentOffset=parentCurve.transform.InverseTransformVector(target-anchor.position);
    }
    foreach(var old in oldBoards)UnityEngine.Object.DestroyImmediate(old.gameObject);
    foreach(var old in oldSlides)UnityEngine.Object.DestroyImmediate(old.gameObject);
    foreach(var old in oldPaths)UnityEngine.Object.DestroyImmediate(old.gameObject);
    PrefabUtility.SaveAsPrefabAsset(root,Layout);AssetDatabase.SaveAssets();
    Debug.Log("Converted seven original boardwalk curves and one slide without altering source saves.");
   } finally { PrefabUtility.UnloadPrefabContents(root); }
  }
  static void Collect(Group group,List<Item> items) { if(group.items!=null)items.AddRange(group.items);if(group.groups!=null)foreach(var child in group.groups)if(child!=null)Collect(child,items); }
  static CurveState ReadState(Item item) { if(item.controllerData==null)return null;var controller=item.controllerData.FirstOrDefault(c=>c!=null && c.id=="Seaside.ItemCurveController" && !string.IsNullOrEmpty(c.json));return controller==null?null:JsonUtility.FromJson<CurveState>(controller.json); }
  static float NearestAnchor(BuildingCurve parent,Vector3 target,int side) {
   float best=float.PositiveInfinity,bestT=0;const int samples=4096;
   for(int i=0;i<=samples;i++){float t=i/(float)samples;float d=(BuildingEditor.CurveAnchor(parent,t,side).position-target).sqrMagnitude;if(d<best){best=d;bestT=t;}}
   float low=Mathf.Max(0,bestT-1f/samples),high=Mathf.Min(1,bestT+1f/samples);
   for(int i=0;i<18;i++){float a=(low*2+high)/3,b=(low+high*2)/3;if((BuildingEditor.CurveAnchor(parent,a,side).position-target).sqrMagnitude<(BuildingEditor.CurveAnchor(parent,b,side).position-target).sqrMagnitude)high=b;else low=a;}
   return (low+high)*.5f;
  }
  static void ConfigureSlide(GameObject prefab) {
   var surface=AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/Shared/Lit_39CED1FF_S0.9.mat");var sides=AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/Shared/Lit_F8EDD5FF_S0.25.mat");var stairs=AssetDatabase.LoadAssetAtPath<Material>("Assets/Material/Shared/Boardwalk Amber.mat");
   if(!surface||!sides||!stairs)throw new InvalidOperationException("Original slide materials missing");
   var root=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(prefab));try {var c=root.GetComponent<BuildingCurve>();if(!c || !c.isSlide || !root.GetComponent<CurveSlideAdapter>())throw new InvalidOperationException("Slide prefab not configured");c.slideSurfaceMaterial=surface;c.slideSideMaterial=sides;c.slideStepMaterial=stairs;PrefabUtility.SaveAsPrefabAsset(root,Slide);}finally{PrefabUtility.UnloadPrefabContents(root);}
  }
 }
}
