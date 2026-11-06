using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 static Bounds MeshBoundsInSpace(Transform root,Transform space){
  bool found=false;var result=new Bounds();
  foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true)){
   if(!filter.sharedMesh)continue;var bounds=filter.sharedMesh.bounds;var matrix=space.worldToLocalMatrix*filter.transform.localToWorldMatrix;
   for(int i=0;i<8;i++){var point=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));point=matrix.MultiplyPoint3x4(point);if(!found){result=new Bounds(point,Vector3.zero);found=true;}else result.Encapsulate(point);}
  }
  if(!found||result.size.x<=.0001f||result.size.y<=.0001f||result.size.z<=.0001f)throw new InvalidOperationException("屋顶 prefab 缺少有效网格");return result;
 }
 Layout CompileHouseAiStage(HouseAiPlan plan,Placed source,Layout scene){
  string uid=source.data.uid;var house=scene.items.Single(i=>i.uid==uid);var root=scene.hierarchy.nodes.Single(n=>n.placedUid==uid);var oldFloors=ActualLayers(source.data);var nativeFloors=oldFloors.Select(f=>f.id).ToList();
  Action<HashSet<string>> remove=ids=>{var nodes=scene.hierarchy.nodes.Where(n=>ids.Contains(n.placedUid??"")||ids.Contains(n.sourceUid??"")).Select(n=>n.id).ToHashSet();var all=scene.hierarchy.nodes.Where(n=>nodes.Any(id=>scene.hierarchy.Descendant(n.id,id))).Select(n=>n.id).ToHashSet();if(scene.hierarchy.nodes.Any(n=>all.Contains(n.id)&&!string.IsNullOrEmpty(n.placedUid)&&!ids.Contains(n.placedUid)))throw new FormatException("待替换物品包含其他下级，请先调整其归属。");scene.items.RemoveAll(i=>ids.Contains(i.uid));scene.hierarchy.nodes.RemoveAll(n=>all.Contains(n.id));scene.hierarchy.Invalidate();};
  if(houseAiRooms){
   var removedFloors=oldFloors.Skip(plan.floors.Count).Select(f=>f.id).ToHashSet();if(scene.items.Any(i=>i.owner==uid&&removedFloors.Contains(i.storey)&&!IsRoof(i.kind))||house.interiorWalls.Any(w=>removedFloors.Contains(w.storey)))throw new FormatException("不能删除仍有内容的楼层；请先移走该层物品。");
   foreach(var n in scene.hierarchy.nodes.Where(n=>n.houseOwner==uid&&n.houseScope=="storey"&&removedFloors.Contains(n.houseStorey)))if(scene.hierarchy.nodes.Any(child=>child.parent==n.id))throw new FormatException("不能删除仍有下级内容的楼层。");
   int next=oldFloors.Select(f=>f.id).DefaultIfEmpty(0).Max()+1;while(nativeFloors.Count<plan.floors.Count)nativeFloors.Add(next++);
   // Keep furniture and functional pieces on their existing floor when its height changes.
   foreach(var item in scene.items.Where(i=>i.owner==uid&&i.storey>0)){int index=oldFloors.FindIndex(f=>f.id==item.storey);if(index<0||index>=plan.floors.Count)continue;float delta=plan.floors[index].height-oldFloors[index].height;item.position+=source.go.transform.TransformVector(Vector3.up*delta);if(item.kind==19&&item.generatedStair.x>0&&index+1<plan.floors.Count)item.generatedStair.y=plan.floors[index+1].height-plan.floors[index].height;}
   foreach(var wall in house.interiorWalls){int index=oldFloors.FindIndex(f=>f.id==wall.storey);if(index>=0&&index<plan.floors.Count)wall.position+=Vector3.up*(plan.floors[index].height-oldFloors[index].height);}
   foreach(var opening in house.windows){var block=source.data.blocks.Find(b=>b.TryOpeningFace(opening,false,out _,out _));if(block==null)continue;int i=oldFloors.FindIndex(f=>f.id==block.storey);if(i>=0&&i<plan.floors.Count)opening.anchor+=Vector3.up*(plan.floors[i].height-oldFloors[i].height);}
   house.storeys=plan.floors.Select((f,i)=>new Storey{id=nativeFloors[i],height=f.height}).ToList();house.baseStorey=nativeFloors[0];house.blocks=plan.rooms.Select(r=>new RoomBlock{uid=r.id,name=r.name,storey=nativeFloors[r.floor-1],origin=r.position,size=r.size}).ToList();house.floorOverrides.RemoveAll(o=>removedFloors.Contains(o.storey));
   scene.hierarchy.nodes.RemoveAll(n=>n.houseOwner==uid&&n.houseScope=="storey"&&removedFloors.Contains(n.houseStorey));
   house.aiSpaces=plan.blueprint?plan.spaces.Select(s=>new HouseBlueprintSpace{id=s.id,name=s.name,floor=nativeFloors[s.floor-1],x=s.x,z=s.z,width=s.width,depth=s.depth}).ToList():new List<HouseBlueprintSpace>();if(!plan.blueprint){house.aiBlueprintFixtures=null;house.aiBlueprintFixtureState=null;}
   }if(houseAiRoofs){house.roofLayerOffset=Vector3.zero;remove(scene.items.Where(i=>i.owner==uid&&IsRoof(i.kind)).Select(i=>i.uid).ToHashSet());}
  var matrix=source.go.transform.localToWorldMatrix;
  Action<Item,string,bool> add=(item,label,exterior)=>{
   item.owner=uid;item.position=matrix.MultiplyPoint3x4(item.position);item.rotation+=house.rotation;item.scale*=house.scale;item.planarScale=new Vector2(item.planarScale.x*house.planarScale.x,item.planarScale.y*house.planarScale.y);item.heightScale*=house.heightScale>0?house.heightScale:1;
   if(string.IsNullOrEmpty(item.uid)||scene.items.Any(i=>i.uid==item.uid))item.uid=Guid.NewGuid().ToString("N");scene.items.Add(item);
   string scope="house-scope:"+uid+":"+(exterior?"exterior":item.storey.ToString());if(!scene.hierarchy.nodes.Any(n=>n.id==scope))scene.hierarchy.nodes.Add(new SceneNode{id=scope,parent=root.id,type=SceneNodeKind.Layer,name=exterior?"室外":item.storey==-1?"屋顶层":item.storey+" 层",houseOwner=uid,houseScope=exterior?"exterior":"storey",houseStorey=item.storey});
   scene.hierarchy.nodes.Add(new SceneNode{id="placed:"+item.uid,parent=scope,name=label,type=SceneNodeKind.Item,placedUid=item.uid,sourceUid=item.uid,houseExterior=exterior});scene.hierarchy.Invalidate();
  };
  if(houseAiRoofs)foreach(var roof in plan.roofs){var bounds=HouseBlueprintProtocol.RoofBounds(roof,plan);var prefab=ResortContentLibrary.Current.Visual(18);var mesh=MeshBoundsInSpace(prefab.transform,prefab.transform);var size=new Vector3((bounds.size.x+roof.overhang*2)/mesh.size.x,roof.height/mesh.size.y,(bounds.size.z+roof.overhang*2)/mesh.size.z);var previous=objects.Find(p=>p.data.owner==uid&&IsRoof(p.data.kind)&&!string.IsNullOrEmpty(roof.id)&&p.data.aiPartId==roof.id);add(new Item{uid=previous?.data.uid,aiPartId=roof.id,aiRoofSpaces=roof.covers,kind=18,storey=-1,position=new Vector3(bounds.center.x-mesh.center.x*size.x,bounds.max.y-mesh.min.y*size.y,bounds.center.z-mesh.center.z*size.z),planarScale=new Vector2(size.x,size.z),heightScale=size.y},(roof.id??plan.rooms.Find(r=>r.id==roof.room).name)+" · 屋顶",false);}
  // Retired AI attachment recipes must never regenerate or overwrite hand-edited fixtures.
  if(houseAiRooms){house.aiBlueprintFixtures=null;house.aiBlueprintFixtureState=null;}
  scene.hierarchy.Invalidate();CommitDocumentProjection(scene);return scene;
 }
 void ApplyHouseAi(){
  string before=null;bool recorded=false;var source=HouseAiTarget;
  try{
   if(source==null||houseAiSnapshot==null||houseAiSnapshot!=HouseAiState(source))throw new FormatException("房屋发生变化或尚未复制提示词，请重新复制并生成。");
   var plan=ParseHouseAiResult(true);before=Snapshot();var scene=JsonUtility.FromJson<Layout>(before);ReadGroupDocument(scene);scene=CompileHouseAiStage(plan,source,scene);string uid=source.data.uid;
   history.Push(before);recorded=true;houseAiOpen=false;Restore(JsonUtility.ToJson(scene));NavigateToPlacedItem(FindItem(uid));NegativeSpaceSystem.Refresh();message="房屋外形 AI 已应用 · Ctrl+Z 撤销";
  }catch(Exception e){if(recorded&&before!=null){try{Restore(before);history.Pop();}catch(Exception rollback){message="恢复原布局失败："+rollback.Message;}}houseAiOpen=true;houseAiStatus="未应用："+e.Message;}
 }
}
}
