using UnityEngine;
namespace Seaside {
// A visual door only: opening detection does not require a trigger or a collider.
public class ResortAutoDoor:MonoBehaviour {
 static Transform viewer;static Material metal;
 [SerializeField] Transform hinge;[SerializeField] float width,height;float angle;int openSide=1;bool open;
 public static void SetViewer(Transform player){viewer=player;}
 public void Initialize(float w,float h,Material material){
  width=w;height=h;
  hinge=new GameObject("Door hinge").transform;hinge.SetParent(transform,false);hinge.localPosition=new Vector3(-w/2+.06f,0,0);
  ResortGeometry.Part(hinge,"Door leaf",new Vector3((w-.12f)/2,0,0),new Vector3(w-.12f,h-.1f,.075f),material);
  for(int i=0;i<4;i++)ResortGeometry.Part(hinge,"Door panel",new Vector3((w-.12f)/2,-h*.32f+i*h*.21f,-.045f),new Vector3(w-.28f,h*.16f,.025f),material);
  if(!metal)metal=ResortContentLibrary.Current.Material(29,"Door handle");
  for(int side=-1;side<=1;side+=2)ResortGeometry.Part(hinge,"Door handle",new Vector3(w-.27f,-.05f,side*.07f),new Vector3(.13f,.045f,.05f),metal);
  foreach(var collider in hinge.GetComponentsInChildren<Collider>()){collider.enabled=false;Destroy(collider);}
 }
 void LateUpdate(){
  if(!hinge)return;
  bool nearby=false;Vector3 local=Vector3.zero;
  if(viewer&&!GetComponentInParent<PlacementPreview>()){
   local=transform.InverseTransformPoint(viewer.position+Vector3.up*.9f);
   // Hysteresis keeps the leaf open until the player has cleared either side.
   nearby=Mathf.Abs(local.x)<width/2+(open?1.1f:.65f)&&Mathf.Abs(local.y)<height/2+.6f&&Mathf.Abs(local.z)<(open?2.5f:1.9f);
  }
  // Positive yaw swings this left-hinged leaf toward local -Z, away from a +Z visitor.
  if(nearby&&!open)openSide=local.z>=0?1:-1;
  open=nearby;angle=Mathf.MoveTowards(angle,open?openSide*100:0,150*Time.deltaTime);hinge.localRotation=Quaternion.Euler(0,angle,0);
 }
}
}
