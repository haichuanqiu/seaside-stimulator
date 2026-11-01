using UnityEngine;
namespace Seaside {
public static partial class ResortGeometry {
 public static GameObject CreateEntrance(){
  var root=new GameObject("房屋入口");Material wood=ResortGeometry.Mat("#A57850"),plank=ResortGeometry.Mat("#C5A365");
  ResortGeometry.Part(root.transform,"Entrance deck",new Vector3(0,-.12f,0),new Vector3(2.4f,.24f,2.4f),wood);
  for(int i=0;i<7;i++)ResortGeometry.Part(root.transform,"Entrance plank",new Vector3(0,.005f,-1.02f+i*.34f),new Vector3(2.4f,.025f,.31f),plank);
  return root;
 }
 public static GameObject CreateWaterVillaPreview(int kind){
  var root=ResortGeometry.Create(0);root.name=ResortGeometry.Names[kind];
  AddPreviewPart(root.transform,31,WaterVillaLayout.EntryPosition,WaterVillaLayout.EntryAngle,1);
  AddPreviewPart(root.transform,1,WaterVillaLayout.PoolPosition,0,.8f);
  AddPreviewPart(root.transform,3,WaterVillaLayout.NetPosition,0,1);
  if(kind==33)AddPreviewPart(root.transform,2,WaterVillaLayout.SlidePosition,WaterVillaLayout.SlideAngle,1);
  return root;
 }
 static void AddPreviewPart(Transform parent,int kind,Vector3 position,float angle,float scale){var part=ResortGeometry.Create(kind);part.transform.SetParent(parent,false);part.transform.localPosition=position;part.transform.localRotation=Quaternion.Euler(0,angle,0);part.transform.localScale=Vector3.one*scale;}

}
}
