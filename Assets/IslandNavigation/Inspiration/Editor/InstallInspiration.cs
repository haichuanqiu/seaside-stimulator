using System;
using CoralBay.Inspiration;
using CoralBay.IslandNavigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CoralBay.Inspiration.Editor {
 public static class InstallInspiration {
  const string ScenePath="Assets/IslandNavigation/Scenes/IslandNavigation.unity", Data="Assets/IslandNavigation/Inspiration/Data";
  static readonly Color Teal=new Color(.09f,.43f,.45f,1),Cream=new Color(.96f,.94f,.88f,1),Ink=new Color(.12f,.24f,.25f,1);
  [MenuItem("Tools/Coral Bay/Configure Inspiration")]
  public static void Install(){
   var scene=SceneManager.GetSceneByPath(ScenePath);if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded || scene.isDirty)throw new InvalidOperationException("Stop Play mode and save the IslandNavigation scene first.");
   var view=UnityEngine.Object.FindFirstObjectByType<IslandView>(FindObjectsInactive.Include);if(!view || !view.page)throw new InvalidOperationException("Island view missing.");
   if(!AssetDatabase.IsValidFolder(Data))AssetDatabase.CreateFolder("Assets/IslandNavigation/Inspiration","Data");
   var defs=new[]{Create("three-houses","三栋房屋","拍摄一张照片，画面中包含至少 3 栋房屋。","普通灵感"),Create("slide-to-sea","滑梯入海","在滑梯上滑行至少 2 米，然后进入大海。","特色灵感")};
   var existing=view.page.transform.Find("Inspiration Panel");if(existing)throw new InvalidOperationException("Inspiration panel already configured.");
   var root=Box(view.page.transform,"Inspiration Panel",new Vector2(.5f,.5f),Vector2.zero,new Vector2(700,470),Cream);var component=root.AddComponent<InspirationPanel>();component.panel=root;
   Label(root.transform,"Title","拍摄灵感",22,Ink,new Vector2(22,-16),new Vector2(520,42));
   var close=Button(root.transform,"Close","关闭",new Vector2(565,-18),new Vector2(110,40));UnityEventTools.AddPersistentListener(close.onClick,component.Close);
   component.rows=new InspirationPanel.Row[2];
   for(int i=0;i<2;i++){
    var row=Box(root.transform,"Inspiration "+i,new Vector2(0,1),new Vector2(20,-78-i*165),new Vector2(660,145),new Color(.89f,.89f,.83f,1));
    var title=Label(row.transform,"Title","",19,Ink,new Vector2(15,-10),new Vector2(460,32));var description=Label(row.transform,"Description","",16,Ink,new Vector2(15,-48),new Vector2(470,68));var status=Label(row.transform,"Status","",16,Ink,new Vector2(525,-10),new Vector2(115,30));
    var done=Button(row.transform,"Complete","直接完成",new Vector2(515,-70),new Vector2(125,48));UnityEventTools.AddIntPersistentListener(done.onClick,component.Complete,i);component.rows[i]=new InspirationPanel.Row{definition=defs[i],title=title,description=description,status=status,complete=done};
   }
   var opener=view.page.transform.Find("灵感 Placeholder");if(!opener)throw new InvalidOperationException("Inspiration entry missing.");var button=opener.GetComponent<Button>();if(!button)button=opener.gameObject.AddComponent<Button>();button.targetGraphic=opener.GetComponent<Image>();UnityEventTools.AddPersistentListener(button.onClick,component.Open);
   UnityEventTools.AddPersistentListener(view.inspirationOpened,component.Bind);UnityEventTools.AddPersistentListener(view.inspirationClosed,component.Unbind);
   root.SetActive(false);EditorUtility.SetDirty(view);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
  }
  static InspirationDefinition Create(string id,string title,string description,string category){string path=Data+"/"+id+".asset";var asset=AssetDatabase.LoadAssetAtPath<InspirationDefinition>(path);if(asset)return asset;asset=ScriptableObject.CreateInstance<InspirationDefinition>();asset.id=id;asset.title=title;asset.description=description;asset.category=category;AssetDatabase.CreateAsset(asset,path);return asset;}
  static GameObject Box(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,Color color){var o=new GameObject(name,typeof(RectTransform),typeof(Image));o.transform.SetParent(parent,false);var r=(RectTransform)o.transform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=pos;r.sizeDelta=size;o.GetComponent<Image>().color=color;return o;}
  static Text Label(Transform parent,string name,string value,int size,Color color,Vector2 pos,Vector2 dimensions){var o=new GameObject(name,typeof(RectTransform),typeof(Text));o.transform.SetParent(parent,false);var r=(RectTransform)o.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=pos;r.sizeDelta=dimensions;var t=o.GetComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");t.text=value;t.fontSize=size;t.color=color;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;return t;}
  static Button Button(Transform parent,string name,string value,Vector2 pos,Vector2 size){var o=Box(parent,name,new Vector2(0,1),pos,size,Teal);var text=Label(o.transform,"Text",value,16,Color.white,new Vector2(0,0),size);text.alignment=TextAnchor.MiddleCenter;var b=o.AddComponent<Button>();b.targetGraphic=o.GetComponent<Image>();return b;}
 }
}
