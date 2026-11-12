using System;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static int[] SimilarKinds(int kind)=>ItemSystem.Replacements(kind);
 bool CanReplaceSelection=>selectionDepth==SelectionDepth.Item&&!preview&&(selectedWindow||selected!=null&&!IsBuilding(selected.data)&&selectedBlock==null);
 bool ReplaceSelected(int kind){
  if(!CanReplaceSelection||Array.IndexOf(SimilarKinds(selectedWindow?(selectedWindow.opening.door?29:selectedWindow.opening.panoramic?20:12):selected.data.kind),kind)<0)return false;
  if(selectedWindow){var wall=selectedWindow.wall;var opening=selectedWindow.opening;if(opening.door==(kind==29||kind==43||kind==45)&&opening.glassDoor==(kind==43)&&opening.slidingDoor==(kind==45)&&opening.panoramic==(kind==20))return true;Remember();opening.door=kind==29||kind==43||kind==45;opening.glassDoor=kind==43;opening.slidingDoor=kind==45;opening.panoramic=kind==20;wall.Rebuild();foreach(var handle in wall.GetComponentsInChildren<WindowHandle>())if(handle.opening==opening)selectedWindow=handle;message=global::Seaside.LocalizedText.Get("9fb682a254e3fdbe");return true;}
  var old=selected;if(old.data.kind==kind)return true;Remember();var d=JsonUtility.FromJson<Item>(JsonUtility.ToJson(old.data));d.kind=kind;int index=objects.IndexOf(old);objects.Remove(old);old.go.SetActive(false);Destroy(old.go);Add(kind,d.position,d.rotation,d.scale,d.windows,d.blocks,d);var replacement=objects[objects.Count-1];objects.Remove(replacement);objects.Insert(Mathf.Min(index,objects.Count),replacement);SelectItemNode(replacement);message=global::Seaside.LocalizedText.Get("0f81f96b94b7ebec")+ResortGeometry.Names[kind]+global::Seaside.LocalizedText.Get("e3bc4f8ea7c076df");return true;
 }
}
}
