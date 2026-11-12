using UnityEngine;

namespace CoralBay.WalkIn {
 // Runtime-only presentation. Neither placement data nor any building API is required.
 public sealed class WalkInFloatingProp : MonoBehaviour {
  public Transform visual;
  Transform viewer, poolSurface;
  Collider[] colliders;
  bool[] previous;
  Renderer[] renderers;
  Vector3 drift, velocity;
  float radius, phase;
  bool active;
  public bool IsFloating => active;
  public void Begin(Transform player, Transform pool) {
   End(); if(!visual)return;
   viewer=player;poolSurface=pool;colliders=GetComponentsInChildren<Collider>(true);previous=new bool[colliders.Length];
   for(int i=0;i<colliders.Length;i++){previous[i]=colliders[i].enabled;colliders[i].enabled=false;}
   renderers=visual.GetComponentsInChildren<Renderer>(true);bool any=false;var bounds=new Bounds();
   foreach(var r in renderers)if(r){if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}
   radius=any?Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z):.5f;
   phase=(GetInstanceID()&1023)*.061f;active=true;
  }
  public void End() {
   if(colliders!=null && previous!=null)for(int i=0;i<colliders.Length && i<previous.Length;i++)if(colliders[i])colliders[i].enabled=previous[i];
   colliders=null;previous=null;active=false;viewer=null;poolSurface=null;drift=velocity=Vector3.zero;
   if(visual){visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;}
  }
  void LateUpdate() {
   if(!active || !visual)return;
   float dt=Mathf.Min(Time.deltaTime,.05f),time=Time.time;var desired=Vector3.ClampMagnitude(-drift*.45f,.38f);
   if(viewer && Mathf.Abs(viewer.position.y-transform.position.y)<2.3f){var away=transform.position+drift-viewer.position;away.y=0;float d=away.magnitude;away=d>.0001f?away/d:Vector3.right;float influence=Mathf.Clamp01((radius+1.62f-d)/1.2f);desired+=away*(1.8f*influence);if(d<radius+.77f){float inward=Vector3.Dot(desired,away);if(inward<0)desired-=away*inward;}}
   velocity=Vector3.MoveTowards(velocity,Vector3.ClampMagnitude(desired,.8f),1.4f*dt);drift=Vector3.ClampMagnitude(drift+velocity*dt,1.2f);
   if(poolSurface){var local=poolSurface.InverseTransformPoint(transform.position+drift);var size=poolSurface.lossyScale;float mx=Mathf.Min(.49f,radius/Mathf.Max(.001f,Mathf.Abs(size.x))),mz=Mathf.Min(.49f,radius/Mathf.Max(.001f,Mathf.Abs(size.z)));local.x=Mathf.Clamp(local.x,-.5f+mx,.5f-mx);local.z=Mathf.Clamp(local.z,-.5f+mz,.5f-mz);var constrained=poolSurface.TransformPoint(local)-transform.position;constrained.y=0;if((constrained-drift).sqrMagnitude>.000001f)velocity=Vector3.zero;drift=constrained;}
   var p=transform.position+drift;float height=poolSurface?poolSurface.position.y+Mathf.Sin(time*1.4f+phase)*.009f:WalkInWater.SeaHeight(p,time);
   visual.position=new Vector3(p.x,height+.035f,p.z);visual.rotation=(poolSurface?Quaternion.identity:Quaternion.FromToRotation(Vector3.up,WalkInWater.SeaNormal(p,time)))*transform.rotation*Quaternion.Euler(Mathf.Sin(time*1.2f+phase)*.35f,0,Mathf.Cos(time*1.05f+phase)*.35f);
  }
  void OnDisable(){End();}
 }
}
