using UnityEngine;
namespace Seaside {
public static class ResortFloorSpace {
 public static GameObject Create()=>ResortContentLibrary.Current.CreateVisual(30);
 public static GameObject Boardwalk(float length){
  var root=new GameObject(global::Seaside.LocalizedText.Get("d0bb062ace1f6a8e"));var wood=ResortContentLibrary.Current.Material(4,"Bezier deck",0);var plank=wood;
  ResortGeometry.Part(root.transform,"Boardwalk",new Vector3(0,.12f,0),new Vector3(3,.24f,length+.06f),wood);
  int n=Mathf.Max(1,Mathf.CeilToInt(length/.38f));float step=length/n;
  for(int i=0;i<n;i++)ResortGeometry.Part(root.transform,"Plank",new Vector3(0,.25f,-length/2+(i+.5f)*step),new Vector3(3,.04f,Mathf.Max(.02f,step-.025f)),plank);
  for(int s=-1;s<=1;s+=2)ResortGeometry.Part(root.transform,"Piling",new Vector3(s*1.3f,-1.5f,0),new Vector3(.2f,3.5f,.2f),wood);
  return root;
 }
}
}
