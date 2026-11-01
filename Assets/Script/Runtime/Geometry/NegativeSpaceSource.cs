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
 public CutAxis axis=CutAxis.Y;
 public float contactDepth=.2f;
 public List<CutContour> contours=new List<CutContour>();
 public CutAxis Axis=>profile?profile.axis:axis;
 public float ContactDepth=>profile?profile.contactDepth:contactDepth;
 public List<CutContour> Contours=>profile?profile.contours:contours;
 public bool Eligible=>isActiveAndEnabled&&!GetComponentInParent<PlacementPreview>();
 void OnEnable(){NegativeSpaceSystem.Sources.Add(this);}
 void OnDisable(){NegativeSpaceSystem.Sources.Remove(this);}
 public static Vector3 Direction(CutAxis a)=>a==CutAxis.X?Vector3.right:a==CutAxis.Y?Vector3.up:Vector3.forward;
 public static Vector3 Point(Vector2 p,float depth,CutAxis a)=>a==CutAxis.X?new Vector3(depth,p.x,p.y):a==CutAxis.Y?new Vector3(p.x,depth,p.y):new Vector3(p.x,p.y,depth);
 public static Vector2 Project(Vector3 p,CutAxis a)=>a==CutAxis.X?new Vector2(p.y,p.z):a==CutAxis.Y?new Vector2(p.x,p.z):new Vector2(p.x,p.y);
 public int Signature(){unchecked{int h=transform.localToWorldMatrix.GetHashCode()*31+(int)Axis;h=h*31+ContactDepth.GetHashCode();h=h*31+Contours.Count;foreach(var c in Contours){h=h*31+c.points.Count;foreach(var p in c.points)h=h*31+p.GetHashCode();}return h;}}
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

