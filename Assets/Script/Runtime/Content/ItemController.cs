using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
// The envelope keeps controller identity separate from its private JSON payload.
[Serializable] public sealed class ItemControllerRecord { public string id,json; }

public abstract class ItemController : MonoBehaviour {
 [SerializeField] string controllerId;
 public string ControllerId => string.IsNullOrEmpty(controllerId)?GetType().FullName:controllerId;
 public abstract string CaptureData();
 public abstract void RestoreData(string json);
 public virtual void BindItem(ResortEditor.Item item){}
 public virtual void BeforeSave(ResortEditor.Item item){}
 public virtual int EditorOrder=>100;
 public virtual void DrawEditor(ItemEditorContext editor){}
}

// Controllers can add controls without depending on the editor implementation.
public sealed class ItemEditorContext {
 readonly Func<Rect,float,float,float,float> slider;
 readonly Action beginChange;
 public readonly float X;
 public readonly GUIStyle LabelStyle;
 public float Y {get;set;}
 public ItemEditorContext(float x,float y,GUIStyle labelStyle,Func<Rect,float,float,float,float> slider,Action beginChange){X=x;Y=y;LabelStyle=labelStyle;this.slider=slider;this.beginChange=beginChange;}
 public float Slider(string label,float value,float min,float max,string suffix=""){
  GUI.Label(new Rect(X,Y,190,24),label+"  "+value.ToString("F2")+suffix,LabelStyle);
  float next=slider(new Rect(X,Y+32,185,20),value,min,max);Y+=65;return next;
 }
 public bool Toggle(string label,bool value){bool next=GUI.Toggle(new Rect(X,Y,190,30),value,label);Y+=40;return next;}
 public bool Button(string label){bool clicked=GUI.Button(new Rect(X,Y,190,34),label);Y+=42;return clicked;}
 public string Text(string label,string value){GUI.Label(new Rect(X,Y,190,24),label,LabelStyle);var next=GUI.TextField(new Rect(X,Y+25,185,28),value??"");Y+=60;return next;}
 public void Change(Action apply){beginChange();apply();}
}

public static class ItemControllers {
 public static void Bind(GameObject root,ResortEditor.Item item){foreach(var controller in Controllers(root).Values)controller.BindItem(item);}
 public static void BeforeSave(GameObject root,ResortEditor.Item item){foreach(var controller in Controllers(root).Values)controller.BeforeSave(item);}
 public static void DrawEditor(GameObject root,ItemEditorContext context){var controllers=new List<ItemController>(Controllers(root).Values);controllers.Sort((a,b)=>{int order=a.EditorOrder.CompareTo(b.EditorOrder);return order!=0?order:string.CompareOrdinal(a.ControllerId,b.ControllerId);});foreach(var controller in controllers)controller.DrawEditor(context);}
 public static string DataFor(List<string> records,string id){if(records==null)return null;foreach(var raw in records){var record=JsonUtility.FromJson<ItemControllerRecord>(raw);if(record!=null&&record.id==id)return record.json;}return null;}
 public static void RemoveData(List<string> records,string id){if(records!=null)records.RemoveAll(raw=>{var record=JsonUtility.FromJson<ItemControllerRecord>(raw);return record!=null&&record.id==id;});}
 public static bool HasData(List<string> records,string id){if(records==null)return false;foreach(var raw in records){var record=JsonUtility.FromJson<ItemControllerRecord>(raw);if(record!=null&&record.id==id)return true;}return false;}
 static Dictionary<string,ItemController> Controllers(GameObject root){
  var result=new Dictionary<string,ItemController>();
  foreach(var controller in root.GetComponentsInChildren<ItemController>(true)){
   if(result.ContainsKey(controller.ControllerId))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("36a212ce610ffa08")+controller.ControllerId);
   result.Add(controller.ControllerId,controller);
  }
  return result;
 }
 public static void Restore(GameObject root,List<string> records){
  var controllers=Controllers(root);if(records==null)return;var seen=new HashSet<string>();
  foreach(var raw in records){var record=JsonUtility.FromJson<ItemControllerRecord>(raw);if(record==null||string.IsNullOrEmpty(record.id)||!seen.Add(record.id))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("22acd269b7185264"));if(controllers.TryGetValue(record.id,out var controller))controller.RestoreData(record.json);}
 }
 public static void Capture(GameObject root,List<string> records){
  if(records==null)throw new ArgumentNullException(nameof(records));var controllers=Controllers(root);var seen=new HashSet<string>();
  for(int i=0;i<records.Count;i++){
   var record=JsonUtility.FromJson<ItemControllerRecord>(records[i]);if(record==null||string.IsNullOrEmpty(record.id)||!seen.Add(record.id))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("22acd269b7185264"));
   if(controllers.TryGetValue(record.id,out var controller)){record.json=controller.CaptureData();records[i]=JsonUtility.ToJson(record);}
  }
  foreach(var pair in controllers)if(seen.Add(pair.Key))records.Add(JsonUtility.ToJson(new ItemControllerRecord{id=pair.Key,json=pair.Value.CaptureData()}));
 }
}
}
