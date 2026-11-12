using CoralBay.Building;
using CoralBay.WalkIn;
using UnityEngine;

namespace CoralBay.IslandNavigation {
 // Optional one-way bridge: neither the building curve nor Walk In references the other.
 public sealed class CurveSlideAdapter : MonoBehaviour {
  public BuildingCurve curve;
  WalkInSlide slide;
  Transform[] points;
  void Awake() {
   if (!curve) curve = GetComponent<BuildingCurve>();
   if (!curve || !curve.isSlide) return;
   // Runtime children are copied when a placed slide is duplicated; rebuild one fresh trigger.
   for (int i=transform.childCount-1;i>=0;i--) { var child=transform.GetChild(i); if(child.name!="Slide interaction")continue; child.gameObject.SetActive(false); Destroy(child.gameObject); }
   var trigger = new GameObject("Slide interaction"); trigger.transform.SetParent(transform,false);
   var sphere = trigger.AddComponent<SphereCollider>(); sphere.isTrigger=true; sphere.radius=1.2f;
   slide=trigger.AddComponent<WalkInSlide>(); points=new Transform[49];
   for(int i=0;i<points.Length;i++) { var p=new GameObject("Slide point"); p.transform.SetParent(trigger.transform,false); points[i]=p.transform; }
   slide.points=points; curve.Changed+=Refresh; Refresh();
  }
  void Refresh() {
   if (!curve || !slide || curve.Count<2) return;
   var start=curve.Evaluate(0); slide.transform.localPosition=start;
   for(int i=0;i<points.Length;i++) points[i].localPosition=curve.Evaluate(i/(float)(points.Length-1))-start+Vector3.up*.15f;
  }
  void OnDestroy() { if (curve) curve.Changed-=Refresh; }
 }
}
