using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public enum CutAxis { X,Y,Z }
[Serializable] public class CutContour {public List<Vector2> points=new List<Vector2>();}
public class PlacementPreview:MonoBehaviour {}
// One local extrusion axis per source. Contact depth only triggers the cut;
// the resulting hole always traverses the entire target thickness.
public class NegativeSpaceSource:MonoBehaviour {
 public NegativeSpaceProfile profile;
 [Tooltip("Optional trigger defining the editable cut volume. Supports Box, Sphere and Capsule.")]
 public Collider triggerVolume;
 [Tooltip("For a Box trigger, fit the existing profile outline into the box instead of making a rectangular hole.")]
 public bool preserveProfileOutline;
 public Transform excludedRoot;
 public CutAxis axis=CutAxis.Y;
 public float contactDepth=.2f;
 public List<CutContour> contours=new List<CutContour>();
 readonly List<CutContour> colliderContours=new List<CutContour>();int colliderSignature;bool colliderCached;Matrix4x4 colliderFrame;float colliderDepth;
 public CutAxis Axis=>triggerVolume?axis:profile?profile.axis:axis;
 public float ContactDepth{get{if(triggerVolume){ReadCollider();return colliderDepth;}return profile?profile.contactDepth:contactDepth;}}
 public List<CutContour> Contours{get{if(triggerVolume){ReadCollider();return colliderContours;}return profile?profile.contours:contours;}}
 public Matrix4x4 SourceMatrix{get{if(triggerVolume){ReadCollider();return colliderFrame;}return transform.localToWorldMatrix;}}
 public bool Eligible=>isActiveAndEnabled&&!GetComponentInParent<PlacementPreview>()&&(!triggerVolume||triggerVolume.enabled&&triggerVolume.isTrigger&&triggerVolume.gameObject.activeInHierarchy&&NegativeSpaceColliderShape.Supported(triggerVolume));
 void ReadCollider(){
  int hash=NegativeSpaceColliderShape.Signature(triggerVolume)^(int)axis;
  if(preserveProfileOutline&&profile){hash=unchecked(hash*31+profile.GetInstanceID());foreach(var contour in profile.contours){hash=unchecked(hash*31+contour.points.Count);foreach(var point in contour.points)hash=unchecked(hash*31+point.GetHashCode());}}
  hash=unchecked(hash*31+(preserveProfileOutline?1:0));if(colliderCached&&hash==colliderSignature)return;
  NegativeSpaceColliderShape.Read(triggerVolume,axis,out colliderFrame,out colliderDepth,colliderContours);
  if(preserveProfileOutline&&profile&&triggerVolume is BoxCollider box)NegativeSpaceColliderShape.FitProfile(profile,box,axis,colliderContours);
  colliderSignature=hash;colliderCached=true;
 }
 void OnEnable(){NegativeSpaceSystem.Sources.Add(this);}
 void OnDisable(){NegativeSpaceSystem.Sources.Remove(this);}
 public static Vector3 Direction(CutAxis a)=>a==CutAxis.X?Vector3.right:a==CutAxis.Y?Vector3.up:Vector3.forward;
 public static Vector3 Point(Vector2 p,float depth,CutAxis a)=>a==CutAxis.X?new Vector3(depth,p.x,p.y):a==CutAxis.Y?new Vector3(p.x,depth,p.y):new Vector3(p.x,p.y,depth);
 public static Vector2 Project(Vector3 p,CutAxis a)=>a==CutAxis.X?new Vector2(p.y,p.z):a==CutAxis.Y?new Vector2(p.x,p.z):new Vector2(p.x,p.y);
 public int Signature(){unchecked{int h=SourceMatrix.GetHashCode()*31+(int)Axis;h=h*31+ContactDepth.GetHashCode();h=h*31+(excludedRoot?excludedRoot.GetInstanceID():0);h=h*31+Contours.Count;foreach(var c in Contours){h=h*31+c.points.Count;foreach(var p in c.points)h=h*31+p.GetHashCode();}return h;}}
 public static void AddNet(GameObject root){var template=ResortContentLibrary.Current.Visual(3).GetComponent<NegativeSpaceSource>();var source=root.AddComponent<NegativeSpaceSource>();source.profile=template.profile;source.axis=template.axis;source.contactDepth=template.contactDepth;foreach(var contour in template.contours)source.contours.Add(new CutContour{points=new List<Vector2>(contour.points)});}

}
public static class NegativeSpaceSystem {
 public static readonly HashSet<NegativeSpaceSource> Sources=new HashSet<NegativeSpaceSource>();
 public static readonly HashSet<CuttableSolid> Targets=new HashSet<CuttableSolid>();
 public static void Refresh(){
  var sources=new List<NegativeSpaceSource>();unchecked{int hash=17;foreach(var s in Sources)if(s&&s.Eligible){sources.Add(s);hash=hash*31+s.Signature();hash=hash*31+s.GetInstanceID();}
  foreach(var target in new List<CuttableSolid>(Targets))if(target&&target.isActiveAndEnabled&&!target.GetComponentInParent<PlacementPreview>())target.Refresh(sources,hash);}
 }
}
}

