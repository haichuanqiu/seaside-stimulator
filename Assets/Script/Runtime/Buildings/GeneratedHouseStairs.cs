using UnityEngine;
namespace Seaside {
public static class GeneratedHouseStairs {
 public static GameObject Create(Vector3 dimensions){
  float width=dimensions.x,rise=dimensions.y,run=dimensions.z;var root=new GameObject(global::Seaside.LocalizedText.Get("d7b31c1d89e74b8f"));var material=ResortContentLibrary.Current.Visual(19).GetComponentInChildren<Renderer>(true).sharedMaterial;
  int steps=Mathf.CeilToInt(rise/.16f);float depth=run/steps;
  for(int i=0;i<steps;i++){float top=rise*(i+1)/steps;ResortGeometry.Part(root.transform,"Step "+(i+1),new Vector3(0,top/2,(i+.5f)*depth),new Vector3(width,top,depth+.002f),material);}
  // Only cut the upper slab. Excluding this root prevents cutting our own treads.
  ResortStairOpening.Add(root.transform,new Vector3(0,rise-.05f,0),width/2+.12f,-.1f,run-.15f,.3f);root.GetComponentInChildren<NegativeSpaceSource>().excludedRoot=root.transform;
  for(int side=-1;side<=1;side+=2){var a=new Vector3(side*(width/2+.05f),.9f,0);var b=new Vector3(a.x,rise+.9f,run);var rail=ResortGeometry.Part(root.transform,"Stair handrail",(a+b)/2,new Vector3(.07f,.07f,(b-a).magnitude),material);rail.transform.rotation=Quaternion.LookRotation(b-a);}
  return root;
 }
}
}
