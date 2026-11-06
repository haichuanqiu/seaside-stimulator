using UnityEngine;
namespace Seaside {
public static class ParametricItemFactory {
 public static bool TryCreate(ResortEditor.Item item,out GameObject visual){
  visual=null;if(item==null)return false;
  if(item.generator=="primitive"){visual=PrimitiveItemVisual.Create(item);return true;}
  if(item.generator=="seaPlatform"){visual=CompositePresetVisual.CreateSeaPlatform();return true;}
  if(item.generator==BezierStairs.Generator){visual=BezierStairs.Create(item.bezierKeys,item.pathWidth);return true;}
  if(item.generator=="stairs"||item.kind==19&&item.generatedStair.x>0){visual=GeneratedHouseStairs.Create(item.generatedStair);return true;}
  if(item.generator=="waterSlide"||item.kind==2&&item.bezierKeys?.Count>=2){visual=BezierWaterSlide.Create(item.bezierKeys,item.pathWidth);return true;}
  if(item.generator=="boardwalk"||item.kind==4&&(item.bezierKeys?.Count>=2||item.boardwalkLength>0)){visual=item.bezierKeys?.Count>=2?BezierBoardwalk.Create(item.bezierKeys,item.pathWidth):ResortFloorSpace.Boardwalk(item.boardwalkLength);return true;}
  return false;
 }
}
}
