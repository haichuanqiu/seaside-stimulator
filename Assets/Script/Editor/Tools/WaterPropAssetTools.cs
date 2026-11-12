using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Seaside {
public static class WaterPropAssetTools {
 const string Prefabs="Assets/Prefab/Resort/WaterProps",Materials="Assets/Material/WaterProps",Meshes="Assets/Mesh/WaterProps";
 static readonly string[] Names={global::Seaside.LocalizedText.Get("4f8829501ba3353d"),global::Seaside.LocalizedText.Get("5b97e38d6427b43b"),global::Seaside.LocalizedText.Get("1eecfbad53c9cd1e"),global::Seaside.LocalizedText.Get("44ea41047ae2dc06"),global::Seaside.LocalizedText.Get("0a1935eb456cc87c")};
 static Material Mat(string name,string hex){string path=Materials+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(!mat){mat=ResortGeometry.Mat(hex,.45f);AssetDatabase.CreateAsset(mat,path);}return mat;}
 static GameObject Part(Transform root,string name,Vector3 pos,Vector3 scale,Material material,PrimitiveType type=PrimitiveType.Sphere,bool collider=false){
  var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(root,false);go.transform.localPosition=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=material;
  foreach(var c in go.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(c);
  if(collider)go.AddComponent<MeshCollider>().sharedMesh=go.GetComponent<MeshFilter>().sharedMesh;return go;
 }
 static void Ring(Transform parent,string name,float radius,float tube,Vector3 position,Vector3 scale,Material first,Material second){
  const int n=72,m=16;var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new[]{new List<int>(),new List<int>()};
  for(int i=0;i<=n;i++)for(int j=0;j<=m;j++){float a=i*Mathf.PI*2/n,b=j*Mathf.PI*2/m;vertices.Add(new Vector3(Mathf.Cos(a)*(radius+tube*Mathf.Cos(b)),tube*Mathf.Sin(b),Mathf.Sin(a)*(radius+tube*Mathf.Cos(b))));uv.Add(new Vector2(i/(float)n,j/(float)m));}
  for(int i=0;i<n;i++)for(int j=0;j<m;j++){int a=i*(m+1)+j,b=a+m+1;var t=triangles[(i/9)%2];t.AddRange(new[]{a,a+1,b,b,a+1,b+1});}
  string path=Meshes+"/"+name+".asset";var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!mesh){mesh=new Mesh{name=name};AssetDatabase.CreateAsset(mesh,path);}mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=2;mesh.SetTriangles(triangles[0],0);mesh.SetTriangles(triangles[1],1);mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
  var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=new[]{first,second};go.AddComponent<MeshCollider>().sharedMesh=mesh;
 }
 static void Fruit(Transform root){
  var red=Mat("Watermelon","#EE685C");var green=Mat("FruitGreen","#64AD69");var orange=Mat("Orange","#FFC15B");var purple=Mat("Grapes","#756294");var gold=Mat("Pineapple","#DDA744");
  var melon=Part(root,"Watermelon bowl",new Vector3(-.27f,.2f,.05f),new Vector3(.56f,.18f,.42f),green);Part(root,"Watermelon flesh",new Vector3(-.27f,.27f,.05f),new Vector3(.48f,.035f,.34f),red);
  for(int i=0;i<5;i++)Part(root,"Melon seeds",new Vector3(-.42f+i*.065f,.29f,.04f+(i%2)*.06f),new Vector3(.017f,.012f,.03f),Mat("Seeds","#5A4036"));
  for(int i=0;i<3;i++)Part(root,"Fresh citrus",new Vector3(.25f+i*.13f,.24f,-.22f+(i%2)*.15f),Vector3.one*.18f,orange);
  for(int i=0;i<9;i++)Part(root,"Grape",new Vector3(-.38f+(i%3)*.09f,.22f+(i/6)*.06f,-.38f+(i/3)*.065f),Vector3.one*.095f,purple);
  Part(root,"Pineapple",new Vector3(.23f,.28f,.26f),new Vector3(.22f,.34f,.22f),gold);
  for(int i=0;i<5;i++){var leaf=Part(root,"Pineapple crown",new Vector3(.23f,.49f,.26f),new Vector3(.04f,.26f,.085f),green);leaf.transform.localRotation=Quaternion.Euler(28,i*72,22);}
 }
 static void Drinks(Transform root){
  var coconut=Mat("Coconut","#A47752");var white=Mat("Ivory","#FFF2D9");var coral=Mat("Coral","#EF8E93");var juice=Mat("Juice","#F6BC54");
  for(int i=0;i<2;i++){
   float x=i==0?-.3f:.3f;Part(root,"Coconut",new Vector3(x,.25f,.12f),new Vector3(.32f,.3f,.32f),coconut);
   Part(root,"Coconut opening",new Vector3(x,.385f,.12f),new Vector3(.2f,.02f,.2f),white,PrimitiveType.Cylinder);
   var straw=Part(root,"Coral straw",new Vector3(x+.04f,.5f,.12f),new Vector3(.018f,.26f,.018f),coral,PrimitiveType.Cube);straw.transform.localRotation=Quaternion.Euler(0,0,-15);
  }
  for(int i=0;i<2;i++){float x=i==0?-.2f:.2f;Part(root,"Juice glass",new Vector3(x,.26f,-.27f),new Vector3(.12f,.16f,.12f),white,PrimitiveType.Cylinder);Part(root,"Mango juice",new Vector3(x,.425f,-.27f),new Vector3(.1f,.01f,.1f),juice,PrimitiveType.Cylinder);}
 }
 static void Create(Transform root,int index){
  var cream=Mat("Ivory","#FFF2D9");var pink=Mat("Coral","#EF8E93");var blue=Mat("OceanBlue","#59BFD8");var mint=Mat("Mint","#82CEBC");var wicker=Mat("Wicker","#C89A65");
  if(index<2){
   Part(root,"Floating tray",new Vector3(0,.045f,0),new Vector3(1.6f,.065f,1.3f),index==0?wicker:cream,PrimitiveType.Cylinder,true);
   Ring(root,"TrayRim"+index,.64f,.055f,new Vector3(0,.12f,0),new Vector3(1.19f,1,.94f),index==0?wicker:cream,index==0?wicker:cream);
   if(index==0){for(int i=-6;i<=6;i++)Part(root,"Woven tray slat",new Vector3(i*.105f,.115f,0),new Vector3(.035f,.012f,Mathf.Sqrt(Mathf.Max(0,1-i*i/49f))*1.12f),cream,PrimitiveType.Cube);Fruit(root);}else Drinks(root);
  }else if(index<4){Ring(root,"SwimRing"+index,.56f,.2f,new Vector3(0,.07f,0),new Vector3(1,.8f,1),index==2?pink:blue,cream);}
  else{
   for(int i=0;i<6;i++)Part(root,"Inflated chamber",new Vector3(-.625f+i*.25f,.08f,0),new Vector3(.29f,.25f,2.5f),i%2==0?mint:cream,PrimitiveType.Sphere,true);
   for(int i=0;i<2;i++)Part(root,"Pillow",new Vector3(i==0?-.38f:.38f,.23f,.91f),new Vector3(.65f,.23f,.45f),cream);
   Ring(root,"FloatCupHolder",.095f,.035f,new Vector3(.62f,.2f,.45f),Vector3.one,pink,pink);
  }
 }
 public static object Build(){
  Directory.CreateDirectory(Prefabs);Directory.CreateDirectory(Materials);Directory.CreateDirectory(Meshes);AssetDatabase.Refresh();
  var library=ResortContentLibrary.Current;if(library.presets.Count<36)throw new InvalidOperationException("Missing existing content before water prop IDs.");
  for(int i=0;i<Names.Length;i++)if(library.presets.Count>36+i&&JsonUtility.FromJson<ResortPresetDefinition>(library.presets[36+i].definition.text).name!=Names[i])throw new InvalidOperationException("Water prop ID is already used by other content: "+(36+i));
  var scene=EditorSceneManager.NewPreviewScene();
  try{for(int i=0;i<Names.Length;i++){
   int id=36+i;var go=new GameObject(Names[i]);UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);Create(go.transform,i);
   var prefab=PrefabUtility.SaveAsPrefabAsset(go,Prefabs+"/"+id+"-"+Names[i]+".prefab");UnityEngine.Object.DestroyImmediate(go);
   var definition=new ResortPresetDefinition{id=id,sortOrder=id,rootVisualId=id,name=Names[i],symbol=i<2?global::Seaside.LocalizedText.Get("fb8866222f9da0b0"):global::Seaside.LocalizedText.Get("1baf29b1a0efa56e"),section=CatalogSection.Water,features=ItemFeatures.WaterSurface|ItemFeatures.GroundAnchored,walkAllowed=true,replacements=i<2?new[]{36,37}:new[]{38,39,40},item=new ResortEditor.Item{kind=id,area=2,scale=1,planarScale=Vector2.one,position=Vector3.up*WaterPropPlacement.SurfaceY},hierarchyInteraction=""};
   string path="Assets/Data/Presets/"+id+"-"+Names[i]+".json";File.WriteAllText(path,JsonUtility.ToJson(definition,true));AssetDatabase.ImportAsset(path);
   var reference=new ResortContentReference{definition=AssetDatabase.LoadAssetAtPath<TextAsset>(path),visual=prefab};if(library.presets.Count==id)library.presets.Add(reference);else library.presets[id]=reference;
  }EditorUtility.SetDirty(library);AssetDatabase.SaveAssets();}
  finally{EditorSceneManager.ClosePreviewScene(scene);}
  EditorApplication.delayCall+=()=>EditorUtility.RequestScriptReload();return new{added=Names,ids=new[]{36,37,38,39,40},category=global::Seaside.LocalizedText.Get("c7b9abadfe91e3e7"),savedAssets=true};
 }
 public static object Check(){
  int meshes=0;for(int id=36;id<=40;id++){
   var definition=ResortItemCatalog.Get(id);if(definition==null||definition.Name!=Names[id-36]||definition.Section!=CatalogSection.Water||!definition.Has(ItemFeatures.WaterSurface)||!definition.Has(ItemFeatures.GroundAnchored)||!ResortItemCatalog.WalkAllowed(id))throw new Exception("Water prop catalog/placement mismatch: "+id);
   var visual=ResortContentLibrary.Current.Visual(id);var renderers=visual.GetComponentsInChildren<Renderer>(true);if(renderers.Length==0)throw new Exception("Empty water prop visual: "+id);
   foreach(var renderer in renderers)foreach(var mat in renderer.sharedMaterials)if(!mat||!AssetDatabase.Contains(mat))throw new Exception("Water prop material was not saved: "+id);
   foreach(var filter in visual.GetComponentsInChildren<MeshFilter>(true)){if(!filter.sharedMesh||filter.sharedMesh.vertexCount==0||!AssetDatabase.Contains(filter.sharedMesh))throw new Exception("Water prop mesh was not saved: "+id);meshes++;}
   var template=ResortContentLibrary.Current.DefaultItem(id);var saved=JsonUtility.FromJson<ResortEditor.Item>(JsonUtility.ToJson(template));if(saved.kind!=id||saved.area!=2||Mathf.Abs(saved.position.y-WaterPropPlacement.SurfaceY)>.0001f)throw new Exception("Water prop template round-trip failed: "+id);
  }
  if(!WaterPropPlacement.TryPoint(new Ray(new Vector3(0,2,0),Vector3.down),6,out var point,out _)||Mathf.Abs(point.y-WaterPropPlacement.SurfaceY)>.0001f)throw new Exception("Water placement ray missed the sea surface");
  if(WaterPropPlacement.TryPoint(new Ray(new Vector3(0,2,0),Vector3.up),6,out _,out _)||WaterPropPlacement.TryPoint(new Ray(new Vector3(0,20,0),Vector3.down),6,out _,out _))throw new Exception("Water placement accepts unreachable water");
  return new{items=5,catalog=true,persistentMeshes=meshes,materials=true,walkPlacement=true,saveRoundTrip=true,sceneUntouched=true};
 }
 public static object CheckFloat(){
  var home=Vector3.zero;var offset=Vector3.zero;var speed=Vector3.zero;var player=new Vector3(1,0,0);const float clearance=1.2f;
  for(int i=0;i<150;i++){WaterPropFloat.Step(ref offset,ref speed,home,player,clearance,.02f);if(Vector3.Distance(home+offset,player)<clearance-.0001f)throw new Exception("Floating prop entered the player clearance");}
  if(offset.x>=-.1f)throw new Exception("Nearby player did not push the prop away");
  offset=new Vector3(3,0,0);speed=Vector3.zero;player=new Vector3(1.5f,0,0);
  for(int i=0;i<600;i++){WaterPropFloat.Step(ref offset,ref speed,home,player,1,.02f);if(Vector3.Distance(home+offset,player)<.9999f)throw new Exception("Returning prop crossed the player");}
  if(offset.magnitude<.1f)throw new Exception("Prop returned through a player blocking its home");
  for(int i=0;i<1600;i++)WaterPropFloat.Step(ref offset,ref speed,home,null,1,.02f);
  if(offset.magnitude>.02f)throw new Exception("Prop did not return after the player left");
  var scene=EditorSceneManager.NewPreviewScene();int disabled=0;
  try{for(int id=36;id<=40;id++){
   var go=UnityEngine.Object.Instantiate(ResortContentLibrary.Current.Visual(id));UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);try{
    var anchor=new Vector3(-10000,WaterPropPlacement.SurfaceY,-10000);go.transform.position=anchor;var drift=go.AddComponent<WaterPropFloat>();drift.SendMessage("OnEnable");
    if(!drift.Floating)throw new Exception("Water prop did not activate at sea level");foreach(var collider in go.GetComponentsInChildren<Collider>(true)){if(collider.enabled)throw new Exception("Floating prop retained a collider");disabled++;}
    if(go.transform.position!=anchor)throw new Exception("Drift changed the saved placement anchor");
    if(!WaterPropFloat.TryPick(new Ray(anchor+Vector3.up*2,Vector3.down),5,out var picked,out _)||picked!=drift)throw new Exception("Collider-free floating prop cannot be selected: "+id);
    go.transform.position+=Vector3.up*5;drift.Configure();bool restored=false;foreach(var collider in go.GetComponentsInChildren<Collider>(true))restored|=collider.enabled;if(drift.Floating||!restored)throw new Exception("Dry placement did not restore its original collisions");
   }finally{var drift=go.GetComponent<WaterPropFloat>();if(drift)drift.SendMessage("OnDisable");UnityEngine.Object.DestroyImmediate(go);}
  }}finally{EditorSceneManager.ClosePreviewScene(scene);}
  return new{props=5,disabledColliders=disabled,avoidance=true,returnAvoidance=true,returnsHome=true,anchorPreserved=true,colliderFreeSelection=true,dryPlacementRestored=true,sceneUntouched=true};
 }
}
}
