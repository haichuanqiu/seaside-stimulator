using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public class BezierWaterSlide:MonoBehaviour {
 static Material water,rail,wood;
 public static List<BezierKey> Default(){return new List<BezierKey>{new BezierKey(new Vector3(0,3,0),new Vector3(0,0,1.5f)),new BezierKey(new Vector3(0,.35f,5),new Vector3(0,-.5f,1.5f))};}
 public static Vector3 Point(List<BezierKey> keys,float t){float scaled=Mathf.Clamp01(t)*(keys.Count-1);int segment=Mathf.Min(keys.Count-2,Mathf.FloorToInt(scaled));return BezierBoardwalk.Point(keys[segment],keys[segment+1],scaled-segment);}
 public static Vector3 Tangent(List<BezierKey> keys,float t)=>(Point(keys,Mathf.Min(1,t+.001f))-Point(keys,Mathf.Max(0,t-.001f)))/Mathf.Max(.00001f,Mathf.Min(1,t+.001f)-Mathf.Max(0,t-.001f));
 public static GameObject Create(List<BezierKey> keys,float width){var root=new GameObject(global::Seaside.LocalizedText.Get("e8bf1c48b731d14e"));root.AddComponent<BezierWaterSlide>().Rebuild(keys,width);return root;}
 public void Rebuild(List<BezierKey> keys,float width){
  foreach(Transform child in transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
  if(keys==null||keys.Count<2)return;
  if(!water)water=ResortContentLibrary.Current.Material(2,"Slide flume");if(!rail)rail=ResortContentLibrary.Current.Material(2,"Raised side");if(!wood)wood=ResortContentLibrary.Current.Material(2,"Ladder step");
  for(int k=0;k<keys.Count-1;k++){
   var a=keys[k];var b=keys[k+1];float length=a.outTangent.magnitude+b.inTangent.magnitude+Vector3.Distance(a.position+a.outTangent,b.position+b.inTangent);
   int count=Mathf.Clamp(Mathf.CeilToInt(length/.22f),8,256);
   for(int i=0;i<count;i++){
    var p=BezierBoardwalk.Point(a,b,i/(float)count)+Vector3.up*.27f;var q=BezierBoardwalk.Point(a,b,(i+1)/(float)count)+Vector3.up*.27f;
    var delta=q-p;if(delta.sqrMagnitude<.000001f)continue;var rotation=Quaternion.LookRotation(delta);var center=(p+q)/2;
    var floor=ResortGeometry.Part(transform,"Slide flume",center,new Vector3(width,.12f,delta.magnitude+.025f),water);floor.transform.localRotation=rotation;
    for(int s=-1;s<=1;s+=2){var side=ResortGeometry.Part(transform,"Raised side",center+rotation*new Vector3(s*(width/2+.02f),.24f,0),new Vector3(.12f,.5f,delta.magnitude+.025f),rail);side.transform.localRotation=rotation;}
   }
  }
  var top=keys[0].position+Vector3.up*.27f;var forward=Tangent(keys,0);forward.y=0;forward=forward.sqrMagnitude>.00001f?forward.normalized:Vector3.forward;
  int steps=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(.4f,top.y)/.22f),2,60);
  for(int i=0;i<steps;i++){float t=(i+1f)/steps;var step=ResortGeometry.Part(transform,"Ladder step",top-forward*(1-t)*2+Vector3.down*(1-t)*Mathf.Max(.4f,top.y),new Vector3(width,.12f,.32f),wood);step.transform.localRotation=Quaternion.LookRotation(forward);}
 }
}
public partial class ResortEditor {
 static bool IsBezierKind(int kind)=>kind==4||kind==2;
 void EnsureSlideCurve(Item data){if(data.bezierKeys==null||data.bezierKeys.Count<2){data.bezierKeys=BezierWaterSlide.Default();data.pathWidth=1.2f;}}
}
}
