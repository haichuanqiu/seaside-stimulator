using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class NegativeSpaceColliderShape {
 public static BoxCollider AttachBox(NegativeSpaceSource source){
  if(source.triggerVolume is BoxCollider current)return current;
  var axis=source.Axis;float depth=source.ContactDepth;Vector2 min=Vector2.one*float.PositiveInfinity,max=Vector2.one*float.NegativeInfinity;
  foreach(var contour in source.Contours)foreach(var point in contour.points){min=Vector2.Min(min,point);max=Vector2.Max(max,point);}if(float.IsInfinity(min.x))throw new System.InvalidOperationException("Negative space has no outline to convert.");
  var child=new GameObject("Negative space trigger");child.layer=2;child.transform.SetParent(source.transform,false);var box=child.AddComponent<BoxCollider>();box.isTrigger=true;box.center=NegativeSpaceSource.Point((min+max)/2,0,axis);box.size=NegativeSpaceSource.Point(max-min,Mathf.Max(.001f,depth),axis);
  source.axis=axis;source.preserveProfileOutline=source.profile;source.triggerVolume=box;return box;
 }
 public static bool Supported(Collider collider)=>collider is BoxCollider||collider is SphereCollider||collider is CapsuleCollider;
 public static int Signature(Collider collider){unchecked{
  int hash=collider.GetInstanceID()^collider.transform.localToWorldMatrix.GetHashCode();
  if(collider is BoxCollider box)return hash^box.center.GetHashCode()^box.size.GetHashCode();
  if(collider is SphereCollider sphere)return hash^sphere.center.GetHashCode()^sphere.radius.GetHashCode();
  if(collider is CapsuleCollider capsule)return hash^capsule.center.GetHashCode()^capsule.radius.GetHashCode()^capsule.height.GetHashCode()^capsule.direction;
  return hash;
 }}
 public static void Read(Collider collider,CutAxis axis,out Matrix4x4 frame,out float depth,List<CutContour> contours){
  contours.Clear();var contour=new CutContour();frame=collider.transform.localToWorldMatrix;depth=0;
  if(collider is BoxCollider box){
   frame*=Matrix4x4.Translate(box.center);var half=NegativeSpaceSource.Project(box.size,axis)/2;depth=box.size[(int)axis];
   contour.points.AddRange(new[]{new Vector2(-half.x,-half.y),new Vector2(half.x,-half.y),new Vector2(half.x,half.y),new Vector2(-half.x,half.y)});
  }else{
   var scale=collider.transform.lossyScale;scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
   float radius=0,straight=0;Vector2 longAxis=Vector2.zero;Vector3 center=Vector3.zero;
   if(collider is SphereCollider sphere){center=sphere.center;radius=sphere.radius*Mathf.Max(scale.x,scale.y,scale.z);depth=radius*2;}
   else if(collider is CapsuleCollider capsule){
    center=capsule.center;int a=(capsule.direction+1)%3,b=(capsule.direction+2)%3;radius=capsule.radius*Mathf.Max(scale[a],scale[b]);float height=Mathf.Max(capsule.height*scale[capsule.direction],2*radius);
    if(capsule.direction==(int)axis)depth=height;else{depth=radius*2;var direction=Vector3.zero;direction[capsule.direction]=1;longAxis=NegativeSpaceSource.Project(direction,axis);straight=height/2-radius;}
   }
   frame=Matrix4x4.TRS(collider.transform.TransformPoint(center),collider.transform.rotation,Vector3.one);
   for(int i=0;i<64;i++){float angle=i*Mathf.PI*2/64;var unit=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));contour.points.Add(unit*radius+longAxis*(Vector2.Dot(unit,longAxis)>=0?straight:-straight));}
  }
  if(depth>.00001f&&contour.points.Count>=3)contours.Add(contour);
 }
 public static void FitProfile(NegativeSpaceProfile profile,BoxCollider box,CutAxis axis,List<CutContour> output){
  Vector2 min=Vector2.one*float.PositiveInfinity,max=Vector2.one*float.NegativeInfinity;
  foreach(var contour in profile.contours)foreach(var point in contour.points){min=Vector2.Min(min,point);max=Vector2.Max(max,point);}if(float.IsInfinity(min.x))return;
  var size=NegativeSpaceSource.Project(box.size,axis);var extent=max-min;var center=(min+max)/2;output.Clear();
  foreach(var contour in profile.contours){var fitted=new CutContour();foreach(var point in contour.points){var p=point-center;fitted.points.Add(new Vector2(p.x*size.x/Mathf.Max(.00001f,extent.x),p.y*size.y/Mathf.Max(.00001f,extent.y)));}output.Add(fitted);}
 }
}
public partial class ResortEditor {
 void BindNegativeTriggers(Placed item){
  if(!item.go||(item.data.kind!=1&&item.data.kind!=3&&item.data.kind!=22&&item.data.kind!=30))return;
  var templates=ResortContentLibrary.Current.Visual(item.data.kind).GetComponentsInChildren<NegativeSpaceSource>(true);var actual=item.go.GetComponentsInChildren<NegativeSpaceSource>(true);
  for(int i=0;i<Mathf.Min(templates.Length,actual.Length);i++)if(templates[i].triggerVolume&&!actual[i].triggerVolume)NegativeSpaceColliderShape.AttachBox(actual[i]);
 }
}
}
