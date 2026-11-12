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
  if(!room||!IsBuilding(CurrentHouse().data)){message=global::Seaside.LocalizedText.Get("1b70e78e24fd6ec6");return;}
  Cancel();tool=13;selected=null;lastBuildBlock=null;category=(int)CatalogSection.Structure;
  preview=new GameObject(global::Seaside.LocalizedText.Get("68440c65174c639a"));var material=ResortGeometry.Mat("#67C7A4");
  ResortGeometry.Part(preview.transform,"Floor preview",new Vector3(0,.01f,0),new Vector3(1,.025f,1),material);
  for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)ResortGeometry.Part(preview.transform,"Volume corner",new Vector3(x*.5f,.5f,z*.5f),new Vector3(.018f,1,.018f),material);
  foreach(var c in preview.GetComponentsInChildren<Collider>()){c.enabled=false;Destroy(c);}
  message=global::Seaside.LocalizedText.Get("1281bf0cdb402acd");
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
  if(clicked){var added=new RoomBlock{origin=p,size=new Vector3(blockWidth,blockHeight,blockDepth)};var owner=CurrentHouse();if(CommitBlock(added)){if(houseBuildMode){lastBuildBlock=added;message=global::Seaside.LocalizedText.Get("d3ebdbf8068a92ef");}else{SelectRoomBlock(added);message=global::Seaside.LocalizedText.Get("d87e1c0140a29b19");}}}
 }
 bool CommitBlock(RoomBlock block){
  var owner=CurrentHouse();if(owner==null)return false;
  if(owner.data.blocks.Count>=24){message=global::Seaside.LocalizedText.Get("2eae012b4ba83a50");return false;}
  // Reject exact duplicates, but permit partially overlapping or unsupported volumes.
  foreach(var b in owner.data.blocks)if((b.origin-block.origin).sqrMagnitude<.0001f&&(b.size-block.size).sqrMagnitude<.0001f){message=global::Seaside.LocalizedText.Get("01d65dbd8abb0922");return false;}
  Remember();EnsureHouse(owner);block.storey=AutoStorey(owner,block.origin.y);owner.data.blocks.Add(block);
  HouseBuilding(owner,true).Initialize(owner.data.Building);
  InitializeFloors(owner);RefreshCutaway();message=global::Seaside.LocalizedText.Get("2e8cc4ed2b29117f");return true;
 }
 void SetLevel(int value){
  activeLevel=Mathf.Clamp(value,0,Layers(CurrentHouse().data).Count-1);floorPreview=true;height=FurnitureHeight;
  target=room.transform.TransformPoint(new Vector3(0,RoomFloor+.65f,0));
  RefreshCutaway();message=global::Seaside.LocalizedText.Get("06841421c9cb8e36")+CurrentLayerName+global::Seaside.LocalizedText.Get("3666d24697497fa3");
 }
 bool RoomContains(Vector3 local){var house=CurrentHouse();var b=HouseBuilding(house);return b&&b.Contains(new Vector3(local.x,local.y+.05f,local.z));}
 bool DrawBlockUI(float x){
  if(tool!=13)return false;
  GUI.Label(new Rect(x,240,190,24),global::Seaside.LocalizedText.Get("b1c481ba03a5815b")+blockWidth.ToString("F1")+" m",small);blockWidth=FineSlider(new Rect(x,271,185,20),blockWidth,2,10);
  GUI.Label(new Rect(x,300,190,24),global::Seaside.LocalizedText.Get("a5aa9303f92b8a7b")+blockDepth.ToString("F1")+" m",small);blockDepth=FineSlider(new Rect(x,331,185,20),blockDepth,2,10);
  GUI.Label(new Rect(x,360,190,24),global::Seaside.LocalizedText.Get("dced2450f2943486")+blockHeight.ToString("F1")+" m",small);blockHeight=FineSlider(new Rect(x,391,185,20),blockHeight,2,6.6f);
  GUI.Label(new Rect(x,420,190,24),global::Seaside.LocalizedText.Get("cd267419dd73cd85")+blockOffset.ToString("F1")+" m",small);blockOffset=FineSlider(new Rect(x,451,185,20),blockOffset,0,3.3f);
  if(houseBuildMode&&GUI.Button(new Rect(x,491,185,34),global::Seaside.LocalizedText.Get("6e836232b38e823f"),button)){var placed=lastBuildBlock;Cancel();if(placed!=null)SelectRoomBlock(placed);return true;}
  GUI.Label(new Rect(x,houseBuildMode?541:491,190,90),global::Seaside.LocalizedText.Get("8628b5a799e0023b"),small);return true;
 }
}
}
