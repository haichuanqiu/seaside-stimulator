using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 int activeLevel;float blockWidth=4,blockDepth=4,blockHeight=3.3f,blockOffset;
 RoomBlock lastBuildBlock;
 List<RoomBlock> housePlacementBlocks;
 static List<RoomBlock> CloneBlocks(List<RoomBlock> source){var copy=new List<RoomBlock>();if(source!=null)foreach(var b in source)copy.Add(new RoomBlock{rotation=b.rotation,uid=b.uid,name=b.name,origin=b.origin,size=b.size,storey=b.storey});return copy;}
 Placed CurrentHouse(){foreach(var o in objects)if(o.go==room)return o;return null;}
 float RoomFloor {get{var house=CurrentHouse();if(house==null)return .26f;var layers=Layers(house.data);return activeLevel<layers.Count?layers[Mathf.Max(0,activeLevel)].height:layers[layers.Count-1].height+(activeLevel-layers.Count+1)*3.3f;}}
 float FurnitureHeight=>room.transform.TransformPoint(new Vector3(0,RoomFloor,0)).y;
 void ChooseBlock(){
  if(!room||CurrentHouse().data.kind!=0){message="先点击一栋水屋，再添加房间体块";return;}
  Cancel();tool=13;selected=null;lastBuildBlock=null;category=(int)CatalogSection.Structure;
  preview=new GameObject("新增房间体块（预览）");var material=ResortGeometry.Mat("#67C7A4");
  ResortGeometry.Part(preview.transform,"Floor preview",new Vector3(0,.01f,0),new Vector3(1,.025f,1),material);
  for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)ResortGeometry.Part(preview.transform,"Volume corner",new Vector3(x*.5f,.5f,z*.5f),new Vector3(.018f,1,.018f),material);
  foreach(var c in preview.GetComponentsInChildren<Collider>()){c.enabled=false;Destroy(c);}
  message="右键单击扩建房间：同层重叠打通，上下重叠贯通；允许悬空";
 }
 void ProcessBlockPointer(Vector2 pos,bool clicked){
  if(!room){Cancel();return;}
  var ray=cam.ScreenPointToRay(pos);float y=RoomFloor+blockOffset;
  bool valid=new Plane(room.transform.up,room.transform.TransformPoint(new Vector3(0,y,0))).Raycast(ray,out float d)&&!OverUI(pos);
  foreach(var r in preview.GetComponentsInChildren<Renderer>())r.enabled=valid;
  if(!valid)return;var p=room.transform.InverseTransformPoint(ray.GetPoint(d));p.y=y;
  if(snap){p.x=Mathf.Round(p.x*2)/2;p.z=Mathf.Round(p.z*2)/2;}
  preview.transform.SetPositionAndRotation(room.transform.TransformPoint(p),room.transform.rotation);
  preview.transform.localScale=Vector3.Scale(room.transform.lossyScale,new Vector3(blockWidth,blockHeight,blockDepth));
  if(clicked){var added=new RoomBlock{origin=p,size=new Vector3(blockWidth,blockHeight,blockDepth)};var owner=CurrentHouse();if(CommitBlock(added)){if(houseBuildMode){lastBuildBlock=added;message="已放置体块 · 可继续放置，完成后点右侧按钮";}else{SelectRoomBlock(added);message="已放置体块并退出拖动，可在右侧调整参数";}}}
 }
 bool CommitBlock(RoomBlock block){
  var owner=CurrentHouse();if(owner==null)return false;
  if(owner.data.blocks.Count>=24){message="每栋房屋最多 24 个体块";return false;}
  // Reject exact duplicates, but permit partially overlapping or unsupported volumes.
  foreach(var b in owner.data.blocks)if((b.origin-block.origin).sqrMagnitude<.0001f&&(b.size-block.size).sqrMagnitude<.0001f){message="这个位置已有相同体块";return false;}
  Remember();EnsureHouse(owner);if(owner.data.blocks.Count==0){var first=DefaultRoomBlock(owner.data);first.storey=owner.data.baseStorey;owner.data.blocks.Add(first);}block.storey=AutoStorey(owner,block.origin.y);owner.data.blocks.Add(block);
  var building=room.GetComponent<ResortBuilding>();if(!building)building=room.AddComponent<ResortBuilding>();building.Initialize(owner.data.blocks,owner.data.windows,owner.data.interiorWalls);
  InitializeFloors(owner);RefreshCutaway();message="已扩建：重叠空间连通，未覆盖顶部保留屋顶";return true;
 }
 void SetLevel(int value){
  activeLevel=Mathf.Clamp(value,0,Layers(CurrentHouse().data).Count-1);floorPreview=true;height=FurnitureHeight;
  target=room.transform.TransformPoint(new Vector3(0,RoomFloor+.65f,0));
  RefreshCutaway();message="正在编辑 "+CurrentLayerName+" · 可放置屋顶或继续扩建";
 }
 bool RoomContains(Vector3 local){var b=room.GetComponent<ResortBuilding>();return b?b.Contains(new Vector3(local.x,local.y+.05f,local.z)):DefaultRoomBlock(CurrentHouse().data).Contains(new Vector3(local.x,local.y+.05f,local.z));}
 bool DrawBlockUI(float x){
  if(tool!=13)return false;
  GUI.Label(new Rect(x,240,190,24),"体块宽度  "+blockWidth.ToString("F1")+" m",small);blockWidth=FineSlider(new Rect(x,271,185,20),blockWidth,2,10);
  GUI.Label(new Rect(x,300,190,24),"体块进深  "+blockDepth.ToString("F1")+" m",small);blockDepth=FineSlider(new Rect(x,331,185,20),blockDepth,2,10);
  GUI.Label(new Rect(x,360,190,24),"空间高度  "+blockHeight.ToString("F1")+" m",small);blockHeight=FineSlider(new Rect(x,391,185,20),blockHeight,2,6.6f);
  GUI.Label(new Rect(x,420,190,24),"离本层高度  "+blockOffset.ToString("F1")+" m",small);blockOffset=FineSlider(new Rect(x,451,185,20),blockOffset,0,3.3f);
  if(houseBuildMode&&GUI.Button(new Rect(x,491,185,34),"完成连续摆放",button)){var placed=lastBuildBlock;Cancel();if(placed!=null)SelectRoomBlock(placed);return true;}
  GUI.Label(new Rect(x,houseBuildMode?541:491,190,90),"同层/上下重叠自动贯通\n未覆盖的顶部是屋顶\n无需支柱，可悬空建造",small);return true;
 }
}
}
