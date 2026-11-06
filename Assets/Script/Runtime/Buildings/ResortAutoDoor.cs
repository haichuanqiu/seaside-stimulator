using UnityEngine;
namespace Seaside {
// A visual door only: opening detection does not require a trigger or a collider.
public class ResortAutoDoor:MonoBehaviour {
 static Transform viewer;static Material metal;
 [SerializeField] Transform hinge;[SerializeField] float width,height;float angle;int openSide=1;bool open;
 readonly Transform[] sliders=new Transform[4];
 float slideDistance,slide;
 public void InitializeSliding(float w,float h,Material frame,bool colliders,bool exterior){
  width=w;height=h;
  float panelWidth=(w-.06f)/6f;
  var glass=colliders?ResortContentLibrary.Current.windowGlassMaterial:frame;
  for(int i=0;i<6;i++){
   bool moving=i>0&&i<5;
   var panel=new GameObject("Sliding door panel").transform;
   panel.SetParent(transform,false);
   panel.localPosition=new Vector3((i-2.5f)*panelWidth,0,moving?(i==1||i==4?.085f:.17f):0);
   if(moving)sliders[i-1]=panel;

   var pane=ResortGeometry.Part(panel,"Sliding door glass",Vector3.zero,new Vector3(panelWidth,h,.028f),glass);
   var renderer=pane.GetComponent<Renderer>();
   renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   if(exterior&&colliders){
    var properties=new MaterialPropertyBlock();properties.SetFloat("_ExteriorCoating",1);
    renderer.SetPropertyBlock(properties);
   }
   for(int side=-1;side<=1;side+=2)
    ResortGeometry.Part(panel,"Sliding door stile",new Vector3(side*(panelWidth-.036f)/2,0,0),new Vector3(.036f,h,.05f),frame);
  }
  slideDistance=panelWidth;
  ResortGeometry.Part(transform,"Sliding door track",new Vector3(0,-h/2+.012f,0),new Vector3(w,.024f,.14f),frame);
 }
 public static void SetViewer(Transform player){viewer=player;}
 public void Initialize(float w,float h,Material material,bool glass=false){
  width=w;height=h;
  hinge=new GameObject("Door hinge").transform;hinge.SetParent(transform,false);hinge.localPosition=new Vector3(-w/2+.06f,0,0);
  ResortGeometry.Part(hinge,"Door leaf",new Vector3((w-.12f)/2,0,0),new Vector3(w-.12f,h-.1f,.075f),glass?ResortContentLibrary.Current.windowGlassMaterial:material).GetComponent<Renderer>().shadowCastingMode=glass?UnityEngine.Rendering.ShadowCastingMode.Off:UnityEngine.Rendering.ShadowCastingMode.On;
  if(!glass)for(int i=0;i<4;i++)ResortGeometry.Part(hinge,"Door panel",new Vector3((w-.12f)/2,-h*.32f+i*h*.21f,-.045f),new Vector3(w-.28f,h*.16f,.025f),material);
  if(!metal){var content=ResortContentLibrary.Current;metal=content.doorHandleMaterial?content.doorHandleMaterial:content.primitiveMaterial;}
  for(int side=-1;side<=1;side+=2)ResortGeometry.Part(hinge,"Door handle",new Vector3(w-.27f,-.05f,side*.07f),new Vector3(.13f,.045f,.05f),metal);
  foreach(var collider in hinge.GetComponentsInChildren<Collider>()){collider.enabled=false;Destroy(collider);}
 }
 void LateUpdate(){
  if(!hinge&&!sliders[0])return;
  bool nearby=false;Vector3 local=Vector3.zero;
  if(viewer&&!GetComponentInParent<PlacementPreview>()){
   local=transform.InverseTransformPoint(viewer.position+Vector3.up*.9f);
   // Hysteresis keeps the leaf open until the player has cleared either side.
   float halfWidth=sliders[0]?2*slideDistance:width/2;
   nearby=Mathf.Abs(local.x)<halfWidth+(open?1.1f:.65f)&&Mathf.Abs(local.y)<height/2+.6f&&Mathf.Abs(local.z)<(open?2.5f:1.9f);
  }
  if(sliders[0]){
   open=nearby;
   slide=Mathf.MoveTowards(slide,open?1:0,1.4f*Time.deltaTime);
   for(int i=0;i<sliders.Length;i++){
    float start=i-1.5f;
    float end=i<2?-2.5f:2.5f;
    var position=sliders[i].localPosition;
    position.x=Mathf.Lerp(start,end,slide)*slideDistance;
    sliders[i].localPosition=position;
   }
   return;
  }
  // Positive yaw swings this left-hinged leaf toward local -Z, away from a +Z visitor.
  if(nearby&&!open)openSide=local.z>=0?1:-1;
  open=nearby;angle=Mathf.MoveTowards(angle,open?openSide*100:0,150*Time.deltaTime);hinge.localRotation=Quaternion.Euler(0,angle,0);
 }
}
}
