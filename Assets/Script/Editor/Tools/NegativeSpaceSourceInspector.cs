using UnityEditor;
using UnityEngine;
namespace Seaside {
[CustomEditor(typeof(NegativeSpaceSource))]
public class NegativeSpaceSourceInspector:Editor {
 public override void OnInspectorGUI(){
  DrawDefaultInspector();var source=(NegativeSpaceSource)target;
  EditorGUILayout.HelpBox("Trigger Volume 决定开洞范围；Axis 决定唯一贯穿方向。调整 Collider 的 Center、Size、Radius 或子节点变换后，开洞会更新。",MessageType.Info);
  if(source.triggerVolume){
   if(!source.triggerVolume.isTrigger)EditorGUILayout.HelpBox("请勾选 Collider 的 Is Trigger，否则该负空间不会生效。",MessageType.Warning);
   if(!NegativeSpaceColliderShape.Supported(source.triggerVolume))EditorGUILayout.HelpBox("当前支持 Box / Sphere / Capsule。复杂形状可使用 Box 配合 Preserve Profile Outline 保留原轮廓。",MessageType.Warning);
   if(GUILayout.Button("选中触发体，编辑 Collider")){Selection.activeGameObject=source.triggerVolume.gameObject;EditorGUIUtility.PingObject(source.triggerVolume);}
  }else if(GUILayout.Button("按现有轮廓生成 Box Trigger")){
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
