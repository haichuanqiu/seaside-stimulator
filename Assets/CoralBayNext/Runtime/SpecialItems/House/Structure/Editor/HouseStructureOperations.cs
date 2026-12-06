using System;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Editor operations combine existing session actions; generated geometry is never saved.
    public static class HouseStructureOperations
    {
        public static string[] FindUnsupportedWallFixtures(IslandBuildingEditor owner,HouseBlockNode block,HouseBlockDefinition replacement)
        {
            if(!replacement||!owner.TryGetNodeObject(block.id,out var current))return Array.Empty<string>();
            owner.RefreshHouseOpenings(current.GetComponentInParent<HouseView>(true));
            var oldWalls=current.GetComponentsInChildren<RuntimeCutSurface>(true).Where(IsWall).ToArray();
            var preview=new GameObject("House replacement wall query");preview.SetActive(false);
            try
            {
                preview.transform.SetPositionAndRotation(block.transform.position,Quaternion.Euler(0,block.transform.yaw,0));
                preview.transform.localScale=Vector3.one*block.transform.scale;
                var view=new GameObject("Core Volume").AddComponent<HouseBlockView>();view.transform.SetParent(preview.transform,false);view.BuildCore(replacement);
                var previous=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;
                view.transform.localScale=Vector3.Scale(block.dimensions,new Vector3(previous.width/replacement.width,previous.wallHeight/replacement.wallHeight,previous.depth/replacement.depth));
                view.SetFootprint(block.footprint);
                var newWalls=view.GetComponentsInChildren<RuntimeCutSurface>(true).Where(IsWall).ToArray();
                var removals=new System.Collections.Generic.List<string>();
                foreach(var item in owner.Session.Document.nodes.OfType<ItemNode>())
                {
                    if(!owner.Session.Document.IsInside(item.id,block.parentId)||!owner.TryGetNodeObject(item.id,out var itemRoot))continue;
                    foreach(var source in itemRoot.GetComponentsInChildren<RuntimeNegativeSpace>(true))
                    {
                        if(!source||!source.volume)continue;
                        bool attached=source.Target?source.Target.transform.IsChildOf(current.transform):oldWalls.Any(w=>w.SupportsOpening(source,true));
                        if(!attached)continue;
                        if(!newWalls.Any(w=>w.SupportsOpening(source,true))){removals.Add(item.id);break;}
                    }
                }
                return removals.ToArray();
            }
            finally{if(Application.isPlaying)UnityEngine.Object.Destroy(preview);else UnityEngine.Object.DestroyImmediate(preview);}
        }
        static bool IsWall(RuntimeCutSurface surface){var part=surface.GetComponent<HouseVisualPart>();return part&&part.kind==HouseVisualPartKind.Wall;}
        static Vector3 UpperPosition(HouseBlockNode source,HouseBlockDefinition lower,HouseBlockDefinition upper)
        {
            var position=source.transform.position;
            float height=source.dimensions.y;
            float upperHeight=lower.wallHeight*height/upper.wallHeight;
            position.y+=((lower.wallBase+lower.wallHeight)*height+lower.UpperSurfaceOffset-upper.wallBase*upperHeight)*source.transform.scale;
            return position;
        }

        public static HouseBlockNode ExistingUpperFloor(BuildingDocument document,HouseBlockNode source,HouseBlockDefinition lower,HouseBlockDefinition upper)
        {
            var position=UpperPosition(source,lower,upper);
            return document.Children(source.parentId).OfType<HouseBlockNode>().FirstOrDefault(block=>
                block.floorIndex==source.floorIndex+1 && (block.transform.position-position).sqrMagnitude<.0001f);
        }

        public static string AddUpperFloor(IslandBuildingEditor owner,string houseId,string sourceId,HouseBlockDefinition plain)
        {
            var document=owner.Session.Document;
            var source=document.Require(sourceId) as HouseBlockNode;
            var house=document.Require(houseId) as HouseNode;
            var definition=source!=null?owner.FindDefinition(source.definitionId) as HouseBlockDefinition:null;
            if(source==null||house==null||source.parentId!=houseId||!definition||!definition.SupportsUpperFloor)
                throw new InvalidOperationException("所选体块的顶部不能新增楼层。");
            if(!plain||!plain.flatRoof)throw new InvalidOperationException("普通平顶体块未配置。");
            var previous=definition;var next=plain;
            var size=new Vector3(previous.width*source.dimensions.x/next.width,previous.wallHeight*source.dimensions.y/next.wallHeight,previous.depth*source.dimensions.z/next.depth);
            var position=UpperPosition(source,previous,next);
            int floor=source.floorIndex+1;
            if(ExistingUpperFloor(document,source,previous,next)!=null)
                throw new InvalidOperationException("该位置已经有上层体块。");
            string created=Guid.NewGuid().ToString("N");
            owner.Session.Execute("向上新增一层",doc=>
            {
                plain.AddBlock(doc,new HouseBlockNode{id=created,parentId=houseId,definitionId=plain.id,footprint=(Vector2[])source.footprint?.Clone(),roofMaterialId=plain.RoofMaterial(null)?.id,floorIndex=floor,dimensions=size,frontEave=plain.defaultEave,backEave=plain.defaultEave,transform=new NodeTransform{position=position,yaw=source.transform.yaw,scale=source.transform.scale}});
                if(!doc.Children(houseId).OfType<HouseFloorNode>().Any(f=>f.index==floor))
                    doc.nodes.Add(new HouseFloorNode{id=Guid.NewGuid().ToString("N"),parentId=houseId,index=floor,elevation=(position.y-house.transform.position.y)/house.transform.scale});
            });
            return created;
        }
        public static void ApplyTransform(IslandBuildingEditor owner,string id,Vector3 position,Vector3 size,float yaw,bool manageFixtures=true)
        {
            var block=(HouseBlockNode)owner.Session.Document.Require(id);
            if(!owner.TryGetNodeObject(id,out var blockRoot))throw new InvalidOperationException("找不到房屋体块。");
            var before=Quaternion.Euler(0,block.transform.yaw,0);var after=Quaternion.Euler(0,yaw,0);
            var definition=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;
            if(!definition)throw new InvalidOperationException("房屋体块定义缺失。");
            var below=owner.Session.Document.Children(block.parentId).OfType<HouseBlockNode>().FirstOrDefault(other=>other.floorIndex==block.floorIndex-1);
            if(below!=null)
            {
                var lowerDefinition=owner.FindDefinition(below.definitionId) as HouseBlockDefinition;
                if(!lowerDefinition)throw new InvalidOperationException("下层体块定义缺失。");
                position.y=below.transform.position.y+(lowerDefinition.wallBase+lowerDefinition.wallHeight)*below.dimensions.y*below.transform.scale+lowerDefinition.UpperSurfaceOffset*below.transform.scale-definition.wallBase*size.y*block.transform.scale;
            }
            var baseView=definition;var baseSize=new Vector3(baseView.width,baseView.wallHeight,baseView.depth);
            var scale=block.transform.scale;var oldSize=Vector3.Scale(baseSize,block.dimensions)*scale;
            var newSize=Vector3.Scale(baseSize,size)*scale;
            var changes=new System.Collections.Generic.List<(string id,Vector3 position,float yaw,bool remove)>();
            if(manageFixtures)
            foreach(var item in owner.Session.Document.nodes.OfType<ItemNode>())
            {
                if(!owner.TryGetNodeObject(item.id,out var obj))continue;
                var source=obj.GetComponentsInChildren<RuntimeNegativeSpace>(true).FirstOrDefault(x=>x.Target&&x.Target.transform.IsChildOf(blockRoot.transform));if(!source||!source.volume)continue;
                var box=source.volume;var center=box.transform.TransformPoint(box.center);var local=Quaternion.Inverse(before)*(center-block.transform.position);
                var normal=Quaternion.Inverse(before)*box.transform.forward;bool wallX=Mathf.Abs(normal.x)>Mathf.Abs(normal.z);
                float halfTangent=0,top=float.NegativeInfinity;
                for(int i=0;i<8;i++)
                {
                    var corner=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var relative=Quaternion.Inverse(before)*(box.transform.TransformPoint(corner)-center);
                    halfTangent=Mathf.Max(halfTangent,Mathf.Abs(wallX?relative.z:relative.x));top=Mathf.Max(top,local.y+relative.y);
                }
                float halfWall=(wallX?newSize.z:newSize.x)*.5f;
                bool remove=halfTangent>halfWall+.001f||top>(baseView.wallBase*size.y*scale+newSize.y)+.001f;
                if(wallX){local.x+=Mathf.Sign(local.x)*(newSize.x-oldSize.x)*.5f;local.z=Mathf.Clamp(local.z,-halfWall+halfTangent,halfWall-halfTangent);}
                else{local.z+=Mathf.Sign(local.z)*(newSize.z-oldSize.z)*.5f;local.x=Mathf.Clamp(local.x,-halfWall+halfTangent,halfWall-halfTangent);}
                var nextCenter=position+after*local;var rotate=after*Quaternion.Inverse(before);
                changes.Add((item.id,nextCenter+rotate*(item.transform.position-center),Mathf.Repeat(item.transform.yaw+yaw-block.transform.yaw,360),remove));
            }
            owner.Session.Transaction("调整体块与门窗",()=>
            {
                foreach(var change in changes)
                {
                    if(change.remove)owner.Layout.Remove(change.id);
                    else{var pose=owner.Session.Document.World(change.id);owner.Session.SetPose(change.id,new WorldPose(change.position,change.yaw,pose.Scale));}
                }
                owner.Session.Execute("调整体块",doc=>
                {
                    var node=(HouseBlockNode)doc.Require(id);
                    var oldFloorHeights=doc.Children(node.parentId).OfType<HouseBlockNode>()
                        .GroupBy(part=>part.floorIndex).ToDictionary(group=>group.Key,group=>group.First().transform.position.y);
                    foreach(var other in doc.Children(node.parentId).OfType<HouseBlockNode>().Where(other=>other.floorIndex==node.floorIndex&&other.id!=node.id))
                    {
                        var otherPosition=other.transform.position;
                        otherPosition.y=position.y;
                        other.transform.position=otherPosition;
                        var dimensions=other.dimensions;
                        dimensions.y=size.y*node.transform.scale/other.transform.scale;
                        other.dimensions=dimensions;
                    }
                    node.transform.position=position;
                    node.transform.yaw=Mathf.Repeat(yaw,360);
                    node.dimensions=size;
                    var lower=node;
                    foreach(var group in doc.Children(node.parentId).OfType<HouseBlockNode>().Where(other=>other.floorIndex>node.floorIndex).GroupBy(other=>other.floorIndex).OrderBy(group=>group.Key))
                    {
                        if(group.Key!=lower.floorIndex+1)break;
                        var lowerView=owner.FindDefinition(lower.definitionId) as HouseBlockDefinition;
                        if(!lowerView)throw new InvalidOperationException("下层体块定义缺失。");
                        float top=lower.transform.position.y+(lowerView.wallBase+lowerView.wallHeight)*lower.dimensions.y*lower.transform.scale;
                        foreach(var upper in group)
                        {
                            var upperView=owner.FindDefinition(upper.definitionId) as HouseBlockDefinition;
                            if(!upperView)throw new InvalidOperationException("上层体块定义缺失。");
                            var upperPosition=upper.transform.position;
                            upperPosition.y=top-upperView.wallBase*upper.dimensions.y*upper.transform.scale;
                            upper.transform.position=upperPosition;
                        }
                        lower=group.First();
                        var upperFloor=doc.Children(node.parentId).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==lower.floorIndex);
                        var parentHouse=doc.Find(node.parentId) as HouseNode;
                        if(upperFloor!=null&&parentHouse!=null)upperFloor.elevation=(lower.transform.position.y-parentHouse.transform.position.y)/parentHouse.transform.scale;
                    }
                    var house=doc.Find(node.parentId) as HouseNode;
                    var floor=doc.Children(node.parentId).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==node.floorIndex);
                    if(house!=null&&floor!=null)floor.elevation=(position.y-house.transform.position.y)/house.transform.scale;
                    foreach(var level in doc.Children(node.parentId).OfType<HouseFloorNode>())
                    {
                        if(!oldFloorHeights.TryGetValue(level.index,out var oldHeight))continue;
                        var movedBlock=doc.Children(node.parentId).OfType<HouseBlockNode>().FirstOrDefault(part=>part.floorIndex==level.index);
                        if(movedBlock==null)continue;
                        float deltaY=movedBlock.transform.position.y-oldHeight;
                        if(Mathf.Abs(deltaY)<.00001f)continue;
                        foreach(var child in doc.ItemsIn(level.id))
                        {
                            // Explicit fixture edits above already moved these items.
                            if(manageFixtures&&changes.Any(change=>change.id==child.id))continue;
                            child.transform.position+=Vector3.up*deltaY;
                        }
                    }
                });
            });
        }
    }
}
