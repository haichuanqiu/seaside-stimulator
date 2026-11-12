using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool boardwalkDown,boardwalkUp;
 void ProcessBoardwalkPointer(Vector2 pos){
  bool down=boardwalkDown;boardwalkDown=boardwalkUp=false;
  var plane=new Plane(Vector3.up,new Vector3(0,height,0));var ray=cam.ScreenPointToRay(pos);
  bool valid=plane.Raycast(ray,out float d)&&!OverUI(pos);if(!preview)return;
  preview.SetActive(valid);if(!valid)return;var point=ray.GetPoint(d);if(snap){point.x=Mathf.Round(point.x*2)/2;point.z=Mathf.Round(point.z*2)/2;}
  preview.transform.SetPositionAndRotation(point,Quaternion.Euler(0,rotation,0));preview.transform.localScale=Vector3.one*scale;
  if(down){Remember();var definition=housePlacementData??new Item{kind=4,bezierKeys=BezierBoardwalk.Default()};Add(4,point,rotation,scale,null,null,definition);var placed=objects[objects.Count-1];FinishPlacement(placed);browseCatalog=true;message=global::Seaside.LocalizedText.Get("4f558dca9d11cc14");}
 }
}
}
