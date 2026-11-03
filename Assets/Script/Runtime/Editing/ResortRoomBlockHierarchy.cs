using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 string parentRoomBlock;
 static string BlockUid(RoomBlock block){if(string.IsNullOrEmpty(block.uid))block.uid=Guid.NewGuid().ToString("N");return block.uid;}
 RoomBlock ParentRoomBlock(){var house=CurrentHouse();return house==null?null:house.data.blocks.Find(b=>BlockUid(b)==parentRoomBlock);}
 string BlockName(RoomBlock block){var house=CurrentHouse();return (!string.IsNullOrWhiteSpace(block.name)?block.name+" · ":"")+"房间体块 "+(house==null?1:house.data.blocks.IndexOf(block)+1).ToString("D2");}
 void SelectRoomBlock(RoomBlock block){var owner=CurrentHouse();if(owner==null||block==null)return;var target=ScopeLocation(owner,EditorScope.Block);target.block=BlockUid(block);target.storey=block.storey;target.outside=false;NavigateToEditorLocation(target);}
 void SetRoomBlockEditorView(RoomBlock block){Cancel();selected=CurrentHouse();selectedBlock=block;parentRoomBlock=BlockUid(block);outdoorArea=false;selectionDepth=SelectionDepth.Item;browseCatalog=false;message="已选中 "+BlockName(block)+" · 下方为它生成的墙体和地板";}
 bool BlockOwnsSurface(RoomBlock block,FloorMembership tag){
  var surface=tag.GetComponent<BuildingSurface>();if(!surface)return false;
  if (surface.axis == 1 && surface.polygon){
   float y = surface.sign < 0 ? block.origin.y : block.origin.y + block.size.y;
   if (Mathf.Abs(surface.top - y) > .001f) return false;
   var bounds = surface.ownedMesh.bounds;
   return bounds.max.x > block.Min.x && bounds.min.x < block.Max.x &&
    bounds.max.z > block.Min.z && bounds.min.z < block.Max.z;
  }
  if (surface.wall && Mathf.Abs(block.rotation) > .0001f){
   if (surface.top <= block.origin.y || surface.bottom >= block.Max.y) return false;
   var normal = Quaternion.Inverse(block.Orientation) * surface.normal;
   int faceAxis = Mathf.Abs(normal.x) > Mathf.Abs(normal.z) ? 0 : 2;
   if (Mathf.Abs(normal[faceAxis]) < .99999f) return false;
   var center = Quaternion.Inverse(block.Orientation) * (surface.transform.localPosition - block.origin);
   int alongAxis = faceAxis == 0 ? 2 : 0;
   return Mathf.Abs(center[faceAxis] - Mathf.Sign(normal[faceAxis]) * block.size[faceAxis] / 2) < .001f &&
    Mathf.Abs(center[alongAxis]) < (block.size[alongAxis] + surface.wall.width) / 2;
  }
  int axis=surface.axis;float plane=surface.transform.localPosition[axis];if(axis==1)plane+=.05f;
  if(Mathf.Abs(plane-(surface.sign<0?block.Min[axis]:block.Max[axis]))>.12f)return false;
  if(axis==1){var p=surface.transform.localPosition;var size=surface.transform.localScale;return p.x+size.x/2>block.Min.x+.001f&&p.x-size.x/2<block.Max.x-.001f&&p.z+size.z/2>block.Min.z+.001f&&p.z-size.z/2<block.Max.z-.001f;}
  int along=axis==0?2:0;var wall=surface.wall;return wall&&surface.top>block.Min.y+.001f&&surface.bottom<block.Max.y-.001f&&surface.transform.localPosition[along]+wall.width/2>block.Min[along]+.001f&&surface.transform.localPosition[along]-wall.width/2<block.Max[along]-.001f;
 }
 List<ChildEntry> RoomBlockChildren(RoomBlock block){
  var result=new List<ChildEntry>();var house=CurrentHouse();if(house==null||block==null)return result;int walls=0,floors=0;
  foreach(var child in RawFloorChildren()){
   if(child.surface&&BlockOwnsSurface(block,child.surface)){child.label=child.surface.wall?"墙体 "+(++walls):child.surface.roof?"屋面":"地板 "+(++floors);result.Add(child);}
   else if(child.item!=null&&StructuralItem(child.item)){
    var p=house.go.transform.InverseTransformPoint(child.item.data.position);if(p.x>=block.Min.x&&p.x<=block.Max.x&&p.z>=block.Min.z&&p.z<=block.Max.z)result.Add(child);
   }
  }return result;
 }
 List<Renderer> RoomBlockRenderers(RoomBlock block){var result=new List<Renderer>();foreach(var c in RoomBlockChildren(block)){if(c.surface){foreach(var r in c.surface.GetComponentsInChildren<Renderer>())if(!r.GetComponentInParent<WindowHandle>())result.Add(r);}else if(c.item!=null)result.AddRange(c.item.go.GetComponentsInChildren<Renderer>());}return result;}
 void RotateRoomBlock(float angle, bool gesture = false){
  var house = CurrentHouse();
  var block = selectedBlock;
  if (house == null || block == null) return;
  if (gesture) BeginParameterChange(); else Remember();
  var turn = Quaternion.Euler(0, Mathf.DeltaAngle(block.rotation, angle), 0);
  foreach (var opening in house.data.windows){
   if (!block.TryOpeningFace(opening, true, out int axis, out int sign)) continue;
   // A shared opening stays with the other block when that block still owns its face.
   if (house.data.blocks.Exists(other => other != block && other.TryOpeningFace(opening, true, out _, out _))) continue;
   opening.anchor = block.origin + turn * (opening.anchor - block.origin);
   opening.defaultEntranceDoor = false;
   var normal = turn * block.Orientation * (axis == 0 ? Vector3.right : Vector3.forward) * sign;
   opening.wall = ResortBuilding.WallPlaneIndex(normal, block.origin + normal * (block.size[axis] / 2));
  }
  block.rotation = Mathf.Repeat(angle, 360);
  RebuildHouseEnvelope(house);
  InitializeFloors(house);
  RefreshCutaway();
  RefreshFloorVisuals();
  NegativeSpaceSystem.Refresh();
  message = "房间体块已旋转 · Ctrl+Z 撤销";
 }
 void TransformRoomBlock(Vector3 worldDelta,Vector2 ratio){
  var house=CurrentHouse();var block=selectedBlock;if(house==null||block==null)return;
  var pivot=block.origin;var inverse=Quaternion.Inverse(block.Orientation);var local=house.go.transform.InverseTransformVector(worldDelta);var min=block.Min;var max=block.Max;
  foreach(var item in objects)if(item.data.owner==house.data.uid&&item.data.storey==block.storey&&!IsHouseExteriorMember(item,house)){
   var p=house.go.transform.InverseTransformPoint(item.data.position);if(p.x<min.x||p.x>max.x||p.z<min.z||p.z>max.z)continue;
   GroupResizeRules.Apply(item.data,house.go.transform.localToWorldMatrix,pivot,ratio,StructuralItem(item));item.data.position+=worldDelta;item.go.transform.position=item.data.position;if(StructuralItem(item))item.go.transform.localScale=ItemScale(item.data);
  }
  foreach(var wall in house.data.interiorWalls)if(wall.storey==block.storey&&wall.position.x>=min.x&&wall.position.x<=max.x&&wall.position.z>=min.z&&wall.position.z<=max.z)InteriorWallData.Transform(wall,pivot,ratio,local);
  foreach(var opening in house.data.windows){
   if(!block.TryOpeningFace(opening,true,out int axis,out int sign))continue;
   opening.defaultEntranceDoor=false;opening.anchor=pivot+block.Orientation*GroupResizeRules.Point(inverse*(opening.anchor-pivot),Vector3.zero,ratio)+local;var normal=block.Orientation*(axis==0?Vector3.right:Vector3.forward)*sign;opening.wall=ResortBuilding.WallPlaneIndex(normal,opening.anchor);
  }
  block.origin+=local;block.size=new Vector3(block.size.x*ratio.x,block.size.y,block.size.z*ratio.y);RebuildHouseEnvelope(house);InitializeFloors(house);RefreshCutaway();RefreshFloorVisuals();NegativeSpaceSystem.Refresh();
 }
}
}
