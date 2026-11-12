using UnityEngine;
namespace Seaside {
// Shared by the flume mesh and first-person ride, in the slide's local space.
public static class ResortSlidePath {
 public static Vector3 Point(float t)=>BezierWaterSlide.Point(BezierWaterSlide.Default(),t)+Vector3.up*.27f;
 public static Vector3 Tangent(float t)=>BezierWaterSlide.Tangent(BezierWaterSlide.Default(),t);
}
public partial class ResortEditor {
 [System.NonSerialized] Placed walkSlide;
 float walkSlideT,walkSlideSpeed,walkSlideCooldown;
 string walkSlideHint;
 void StopWalkSlide(){walkSlide=null;walkSlideHint=null;if(walkController&&walkBody)walkController.enabled=true;}
 bool TickWalkSlide(float dt,bool use){
  walkSlideHint=null;
  if(walkSlide!=null){
   if(!walkSlide.go){StopWalkSlide();return false;}
   var tr=walkSlide.go.transform;
   float slope=-tr.TransformVector(BezierWaterSlide.Tangent(walkSlide.data.bezierKeys,walkSlideT)).normalized.y;
   walkSlideSpeed=Mathf.Min(9,walkSlideSpeed+Mathf.Max(1,9.81f*slope)*dt);
   float length=tr.TransformVector(BezierWaterSlide.Tangent(walkSlide.data.bezierKeys,walkSlideT)).magnitude;
   walkSlideT=Mathf.Min(1,walkSlideT+walkSlideSpeed*dt/Mathf.Max(.1f,length));
   // Feet follow the flume; eye height remains in world metres, regardless of item scale.
   walkBody.transform.position=tr.TransformPoint(BezierWaterSlide.Point(walkSlide.data.bezierKeys,walkSlideT)+Vector3.up*.27f)+Vector3.up*.12f;
   walkSlideHint=global::Seaside.LocalizedText.Get("96e9608f9a2da19b");
   if(walkSlideT>=1){
    var direction=tr.TransformVector(BezierWaterSlide.Tangent(walkSlide.data.bezierKeys,1));direction.y=0;direction.Normalize();
    walkBody.transform.position+=direction*.65f;
    StopWalkSlide();walkVertical=-2;walkSlideCooldown=Time.time+1.5f;message=global::Seaside.LocalizedText.Get("969e90bbf7b5b5e8");
   }
   UpdateWalkCamera();return true;
  }
  if(Time.time<walkSlideCooldown)return false;
  foreach(var item in objects){
   if(item.data.kind!=2||!item.go||!item.go.activeInHierarchy)continue;
   var tr=item.go.transform;var foot=walkBody.transform.position;
   EnsureSlideCurve(item.data);var top=tr.TransformPoint(item.data.bezierKeys[0].position+Vector3.up*.27f);
   var localTop=item.data.bezierKeys[0].position+Vector3.up*.27f;var approach=BezierWaterSlide.Tangent(item.data.bezierKeys,0);approach.y=0;approach=approach.sqrMagnitude>.00001f?approach.normalized:Vector3.forward;var bottom=tr.TransformPoint(localTop-approach*2-Vector3.up*Mathf.Max(.4f,localTop.y));
   bool atTop=Vector3.Distance(foot,top)<.85f;
   bool atLadder=Vector3.Distance(foot,bottom)<2.2f;
   if(!atTop&&!atLadder)continue;
   walkSlideHint=global::Seaside.LocalizedText.Get("575034531813bf1f");
   if(!atTop&&!use)continue;
   walkSlide=item;walkSlideT=0;walkSlideSpeed=2;walkController.enabled=false;
   ResetWalkDeletion();selected=null;walkAimItem=null;walkAimName="";
   if(walkGhost)walkGhost.SetActive(false);
   var forward=tr.TransformVector(BezierWaterSlide.Tangent(item.data.bezierKeys,0));walkYaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;walkPitch=18;
   message=global::Seaside.LocalizedText.Get("2150b80fec0abb23");return TickWalkSlide(dt,false);
  }
  return false;
 }
}
}
