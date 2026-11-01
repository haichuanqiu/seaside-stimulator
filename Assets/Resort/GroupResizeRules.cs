using UnityEngine;
namespace Seaside {
// Resizing a layout repositions all members; only structural members change dimensions.
public static class GroupResizeRules {
 public static Vector3 Point(Vector3 point,Vector3 pivot,Vector2 ratio){var d=point-pivot;return pivot+new Vector3(d.x*ratio.x,d.y,d.z*ratio.y);}
 public static void Apply(ResortEditor.Item item,Matrix4x4 house,Vector3 pivot,Vector2 ratio,bool structural){
  item.position=house.MultiplyPoint3x4(Point(house.inverse.MultiplyPoint3x4(item.position),pivot,ratio));
  if(!structural)return;var scale=item.planarScale;if(scale.x<=0||scale.y<=0)scale=Vector2.one;item.planarScale=new Vector2(scale.x*ratio.x,scale.y*ratio.y);
 }
}
}
