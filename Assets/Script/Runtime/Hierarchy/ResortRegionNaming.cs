using System;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string regionRenameId,regionRenameDraft;bool focusRegionRename;
 void DrawEditableHierarchyTitle(float x){
  var node=GraphNode(hierarchySelection);bool region=node!=null&&node.type==SceneNodeKind.Region&&!room&&!preview;
  if(!region){regionRenameId=null;GUI.Label(new Rect(x,118,195,30),HierarchyTitle,title);return;}
  if(regionRenameId!=node.id){
   GUI.Label(new Rect(x,118,158,30),node.name,title);
   if(GUI.Button(new Rect(x+162,119,30,28),new GUIContent("✎",global::Seaside.LocalizedText.Get("1234778c90433ccf")))){regionRenameId=node.id;regionRenameDraft=node.name;focusRegionRename=true;}
   return;
  }
  GUI.SetNextControlName("RegionNameInput");regionRenameDraft=GUI.TextField(new Rect(x,119,151,28),regionRenameDraft??"");
  if(focusRegionRename){GUI.FocusControl("RegionNameInput");focusRegionRename=false;}
  var ev=Event.current;bool enter=ev.type==EventType.KeyDown&&(ev.keyCode==KeyCode.Return||ev.keyCode==KeyCode.KeypadEnter);bool cancel=ev.type==EventType.KeyDown&&ev.keyCode==KeyCode.Escape;
  if(GUI.Button(new Rect(x+156,119,38,28),global::Seaside.LocalizedText.Get("fac2a67ad87807c4"))||enter){var value=(regionRenameDraft??"").Trim();if(value.Length>0&&value!=node.name){Remember();node.name=value;message=global::Seaside.LocalizedText.Get("0c5f0767c500fa2c")+value;}regionRenameId=null;GUI.FocusControl(null);if(enter)ev.Use();}
  else if(cancel){regionRenameId=null;GUI.FocusControl(null);ev.Use();}
 }
}
}
