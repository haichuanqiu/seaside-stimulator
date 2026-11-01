using UnityEngine;
namespace Seaside {
public static class ResortFloorSpace {
 public static GameObject Create(){
  var root=new GameObject("地板空间");
  var trim=ResortGeometry.Mat("#9C7048");
  for(int s=-1;s<=1;s+=2){
   ResortGeometry.Part(root.transform,"Opening edge",new Vector3(s*1.05f,.012f,0),new Vector3(.06f,.025f,3.06f),trim);
   ResortGeometry.Part(root.transform,"Opening edge",new Vector3(0,.012f,s*1.5f),new Vector3(2.1f,.025f,.06f),trim);
  }
  ResortStairOpening.Add(root.transform,Vector3.zero,1.02f,-1.47f,1.47f,.4f);
  // A trigger makes the empty area selectable without closing the walkable opening.
  var pick=root.AddComponent<BoxCollider>();pick.center=Vector3.zero;pick.size=new Vector3(2.1f,.04f,3);pick.isTrigger=true;
  return root;
 }
 public static GameObject Boardwalk(float length){
  var root=new GameObject("木栈道");var wood=ResortGeometry.Mat("#A57850");var plank=ResortGeometry.Mat("#C5A365");
  ResortGeometry.Part(root.transform,"Boardwalk",new Vector3(0,.12f,0),new Vector3(3,.24f,length+.06f),wood);
  int n=Mathf.Max(1,Mathf.CeilToInt(length/.38f));float step=length/n;
  for(int i=0;i<n;i++)ResortGeometry.Part(root.transform,"Plank",new Vector3(0,.25f,-length/2+(i+.5f)*step),new Vector3(3,.04f,Mathf.Max(.02f,step-.025f)),plank);
  for(int s=-1;s<=1;s+=2)ResortGeometry.Part(root.transform,"Piling",new Vector3(s*1.3f,-1.5f,0),new Vector3(.2f,3.5f,.2f),wood);
  return root;
 }
}
}
