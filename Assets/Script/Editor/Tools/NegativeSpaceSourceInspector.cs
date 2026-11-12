using UnityEditor;
using UnityEngine;
namespace Seaside {
[CustomEditor(typeof(NegativeSpaceSource))]
public class NegativeSpaceSourceInspector:Editor {
 public override void OnInspectorGUI(){
  DrawDefaultInspector();var source=(NegativeSpaceSource)target;
  EditorGUILayout.HelpBox(global::Seaside.LocalizedText.Get("c5ed4576fa6eff6f"),MessageType.Info);
  if(source.triggerVolume){
   if(!source.triggerVolume.isTrigger)EditorGUILayout.HelpBox(global::Seaside.LocalizedText.Get("51d4ed4df7085eb1"),MessageType.Warning);
   if(!NegativeSpaceColliderShape.Supported(source.triggerVolume))EditorGUILayout.HelpBox(global::Seaside.LocalizedText.Get("7674a07a20badf7d"),MessageType.Warning);
   if(GUILayout.Button(global::Seaside.LocalizedText.Get("bf4efe04e2803302"))){Selection.activeGameObject=source.triggerVolume.gameObject;EditorGUIUtility.PingObject(source.triggerVolume);}
  }else if(GUILayout.Button(global::Seaside.LocalizedText.Get("4623757611f0778b"))){
   Undo.RecordObject(source,"Create negative space trigger");try{var box=NegativeSpaceColliderShape.AttachBox(source);Undo.RegisterCreatedObjectUndo(box.gameObject,"Create negative space trigger");EditorUtility.SetDirty(source);Selection.activeGameObject=box.gameObject;}catch(System.Exception e){Debug.LogWarning(e.Message,source);}
  }
 }
 void OnSceneGUI(){
  var source=(NegativeSpaceSource)target;if(!source.Eligible)return;var matrix=Handles.matrix;var color=Handles.color;Handles.matrix=source.SourceMatrix;Handles.color=new Color(.7f,.25f,1,.9f);
  foreach(var contour in source.Contours)for(int i=0;i<contour.points.Count;i++){var a=contour.points[i];var b=contour.points[(i+1)%contour.points.Count];float half=source.ContactDepth/2;var a0=NegativeSpaceSource.Point(a,-half,source.Axis);var a1=NegativeSpaceSource.Point(a,half,source.Axis);Handles.DrawLine(a0,NegativeSpaceSource.Point(b,-half,source.Axis));Handles.DrawLine(a1,NegativeSpaceSource.Point(b,half,source.Axis));Handles.DrawLine(a0,a1);}
  Handles.matrix=matrix;Handles.color=color;
 }
}
}
