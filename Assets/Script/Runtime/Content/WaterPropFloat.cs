using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[DefaultExecutionOrder(200)]
public class WaterPropFloat:MonoBehaviour {
 static readonly HashSet<WaterPropFloat> active=new HashSet<WaterPropFloat>();
 static Transform viewer;static bool paused;
 [SerializeField] Transform visual;
 [SerializeField] Collider[] colliders;
 [SerializeField] bool[] originalCollision;
 Renderer[] renderers;Vector3 offset,velocity;Matrix4x4 previousMatrix;float radius,phase;bool floating;
 public bool Floating=>floating;
 public static void SetViewer(Transform player,bool pause=false){viewer=player;paused=pause;}
 public void Configure(){
  if(!visual){visual=new GameObject("Water drift visual").transform;visual.SetParent(transform,false);var children=new List<Transform>();foreach(Transform child in transform)if(child!=visual)children.Add(child);foreach(var child in children)child.SetParent(visual,false);}
  if(colliders==null||originalCollision==null||colliders.Length!=originalCollision.Length){colliders=GetComponentsInChildren<Collider>(true);originalCollision=new bool[colliders.Length];for(int i=0;i<colliders.Length;i++)originalCollision[i]=colliders[i].enabled;}
  renderers=visual.GetComponentsInChildren<Renderer>(true);phase=(GetInstanceID()&1023)*.061f;previousMatrix=transform.localToWorldMatrix;MeasureRadius();ApplyWaterState();
 }
 void OnEnable(){active.Add(this);Configure();}
 void OnDisable(){active.Remove(this);RestoreVisual();RestoreCollision();}
 void MeasureRadius(){bool any=false;var bounds=new Bounds();foreach(var r in renderers)if(r){if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}radius=any?Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z):.5f;}
 bool AtWater(){
  if(GetComponentInParent<PlacementPreview>())return false;
  if(PoolWater.At(transform.position,out float poolLevel)&&Mathf.Abs(transform.position.y-poolLevel)<.22f)return true;
  // The root remains the saved placement anchor. Props on tables/decks retain their collisions.
  var hits=Physics.RaycastAll(transform.position+Vector3.up*.2f,Vector3.down,.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
  Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
  foreach(var hit in hits)if(!hit.transform.IsChildOf(transform)&&!hit.transform.GetComponentInParent<PlacementPreview>()&&hit.normal.y>.6f&&Mathf.Abs(hit.point.y-transform.position.y)<.22f){string name=hit.transform.name;var renderer=hit.transform.GetComponent<Renderer>();if(hit.transform.GetComponentInParent<PoolWater>()||name.IndexOf("water",StringComparison.OrdinalIgnoreCase)>=0||renderer&&renderer.sharedMaterial&&renderer.sharedMaterial.shader.name=="Seaside/Lagoon")return true;return false;}
  return Mathf.Abs(transform.position.y-WaterPropPlacement.SurfaceY)<.22f;
 }
 void RestoreCollision(){if(colliders==null||originalCollision==null)return;for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=originalCollision[i];}
 void RestoreVisual(){offset=velocity=Vector3.zero;if(visual){visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;}}
 void ApplyWaterState(){
  bool onWater=AtWater();if(onWater){for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=false;}
  else if(floating){RestoreVisual();RestoreCollision();}
  floating=onWater;
 }
 void LateUpdate(){
  if(!visual)Configure();
  if(transform.localToWorldMatrix!=previousMatrix){RestoreVisual();previousMatrix=transform.localToWorldMatrix;MeasureRadius();}
  ApplyWaterState();if(!floating||paused)return;
  Vector3? player=viewer&&Mathf.Abs(viewer.position.y-transform.position.y)<2.3f?viewer.position:(Vector3?)null;
  Step(ref offset,ref velocity,transform.position,player,radius+.42f,Mathf.Min(Time.deltaTime,.05f));
  // Water containment takes priority over player clearance in tight corners.
  if(PoolWater.ClampToPool(transform.position,transform.position+offset,radius,out var contained,out _)){
   var nextOffset=contained-transform.position;nextOffset.y=0;
   if(Mathf.Abs(nextOffset.x-offset.x)>.0001f)velocity.x=0;
   if(Mathf.Abs(nextOffset.z-offset.z)>.0001f)velocity.z=0;
   offset=nextOffset;
  }
  var surface=transform.position+offset;bool inPool=PoolWater.At(surface,out float poolHeight);surface.y=inPool?poolHeight+.035f+Mathf.Sin(Time.time*1.4f+phase)*.009f:OceanWaves.FloatingHeight(surface,Time.time)+.035f;
  visual.position=surface;
  visual.rotation=(inPool?Quaternion.identity:OceanWaves.FloatingTilt(surface,Time.time))*transform.rotation*Quaternion.Euler(Mathf.Sin(Time.time*1.2f+phase)*.35f,0,Mathf.Cos(Time.time*1.05f+phase)*.35f);
 }
 public static void Step(ref Vector3 displacement,ref Vector3 speed,Vector3 home,Vector3? player,float clearance,float dt){
  if(dt<=0)return;displacement.y=0;speed.y=0;
  var desired=Vector3.ClampMagnitude(-displacement*.45f,.38f);
  if(player.HasValue){var away=home+displacement-player.Value;away.y=0;float distance=away.magnitude;away=distance>.0001f?away/distance:displacement.sqrMagnitude>.0001f?displacement.normalized:Vector3.right;
   float influence=Mathf.Clamp01((clearance+1.2f-distance)/1.2f);desired+=away*(1.8f*influence);
   if(distance<clearance+.35f){float inward=Vector3.Dot(desired,away);if(inward<0)desired-=away*inward;}
  }
  // Steer toward a reachable target; never project position out of the player.
  desired=Vector3.ClampMagnitude(desired,.8f);
  var current=home+displacement;
  if(PoolWater.ClampToPool(home,current+desired*.55f,Mathf.Max(0,clearance-.42f),out var target,out _)){
   var reachable=(target-current)/.55f;reachable.y=0;
   desired=Vector3.ClampMagnitude(reachable,.8f);
  }
  speed=Vector3.MoveTowards(speed,desired,1.4f*dt);var next=current+speed*dt;
  displacement=next-home;displacement.y=0;if(!player.HasValue&&displacement.sqrMagnitude<.000004f&&speed.sqrMagnitude<.000004f)displacement=speed=Vector3.zero;
 }
 public static bool TryPick(Ray ray,float maxDistance,out WaterPropFloat result,out float distance){
  result=null;distance=maxDistance;foreach(var prop in active){if(!prop||!prop.floating||!prop.visual||!prop.gameObject.activeInHierarchy)continue;bool any=false;var bounds=new Bounds();foreach(var r in prop.renderers)if(r&&r.enabled&&r.gameObject.activeInHierarchy){if(!any){bounds=r.bounds;any=true;}else bounds.Encapsulate(r.bounds);}if(any&&bounds.IntersectRay(ray,out float hit)&&hit<distance){distance=hit;result=prop;}}
  return result;
 }
}
public partial class ResortEditor {
 void BindWaterProp(Placed item){if(item.go&&ItemSystem.Has(item.data.kind,ItemFeatures.WaterSurface)){var drift=item.go.GetComponent<WaterPropFloat>()??item.go.AddComponent<WaterPropFloat>();drift.Configure();}}
}
}
