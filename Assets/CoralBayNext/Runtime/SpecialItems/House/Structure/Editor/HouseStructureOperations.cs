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
        internal static Vector2[] PlanOutline(HouseBlockDefinition def,Vector2[] vertices,Vector3 at,Vector3 dimensions,float factor,float heading)
        {
            var rotation=Quaternion.Euler(0,heading,0);
            return (vertices??HouseFootprint.Rectangle).Select(p=>{
                var world=at+rotation*new Vector3(p.x*def.width*dimensions.x*factor,0,p.y*def.depth*dimensions.z*factor);
                return new Vector2(world.x,world.z);
            }).ToArray();
        }

        internal static Vector3 SnapRoom(IslandBuildingEditor owner,string house,int level,string skip,HouseBlockDefinition type,
            Vector2[] footprint,Vector3 position,Vector3 size,float scale,float yaw,Vector3 resizeDirections=default,System.Action<bool> reportMatch=null)
        {
            if(!owner.AutoAlignmentEnabled){reportMatch?.Invoke(false);return position;}
            var moving=PlanOutline(type,footprint,position,size,scale,yaw);
            Vector2 offset=Vector2.zero;
            float limit=.075f*scale;
            float bestX=limit,bestZ=limit;
            float cornerLimit=limit*limit;
            Vector2? stackedCorner=null;
            Vector2 xOffset=default,zOffset=default;
            bool xStacked=false,zStacked=false;
            var axes=Quaternion.Euler(0,yaw,0);
            bool resizing=resizeDirections!=Vector3.zero;
            foreach(var peer in owner.Session.Document.Children(house).OfType<HouseBlockNode>())
            {
                bool adjacent=Mathf.Abs(peer.floorIndex-level)==1;
                if(peer.id==skip || (peer.floorIndex!=level && !adjacent) || owner.FindDefinition(peer.definitionId) is not HouseBlockDefinition other)continue;
                var fixedPoints=PlanOutline(other,peer.footprint,peer.transform.position,peer.dimensions,peer.transform.scale,peer.transform.yaw);
                for(int i=0;i<moving.Length;i++)
                {
                    var a=moving[i];var edge=moving[(i+1)%moving.Length]-a;
                    var along=edge.normalized;var normal=Vector2.Perpendicular(along);
                    for(int j=0;j<fixedPoints.Length;j++)
                    {
                        var b=fixedPoints[j];var c=fixedPoints[(j+1)%fixedPoints.Length];
                        if(adjacent && !resizing && (b-a).sqrMagnitude<cornerLimit)
                          {
                              stackedCorner=b-a;cornerLimit=(b-a).sqrMagnitude;
                          }
                          float orientation=Vector2.Dot(along,(c-b).normalized);
                        if(Mathf.Abs(orientation)<.99999f)continue;
                        float u=Vector2.Dot(b-a,along),v=Vector2.Dot(c-a,along);
                        float overlap=Mathf.Min(edge.magnitude,Mathf.Max(u,v))-Mathf.Max(0,Mathf.Min(u,v));
                        if(overlap < .025f*scale)continue;
                        float gap=Vector2.Dot(b-a,normal);
                        var local=Quaternion.Inverse(axes)*new Vector3(-normal.x,0,-normal.y);
                        bool onX=Mathf.Abs(local.x)>Mathf.Abs(local.z);
                        if(resizing && (onX?local.x*resizeDirections.x:local.z*resizeDirections.z)<.99f)continue;
                        float distance=Mathf.Abs(gap);
                        bool preferStack=resizing && adjacent;
                        bool hasStack=onX?xStacked:zStacked;
                        if(distance>=limit || (!preferStack && hasStack) ||
                            (preferStack==hasStack && distance>=(onX?bestX:bestZ)))continue;
                        var correction=normal*(gap-(!adjacent && orientation<0?.0001f*scale:0));
                        if(onX){bestX=distance;xOffset=correction;xStacked=preferStack;}
                        else{bestZ=distance;zOffset=correction;zStacked=preferStack;}
                    }
                }
            }
            reportMatch?.Invoke(stackedCorner.HasValue || bestX<limit || bestZ<limit);
            offset=stackedCorner ?? (xOffset+zOffset);
            return position+new Vector3(offset.x,0,offset.y);
        }

        internal static void InheritFinishes(IslandBuildingEditor owner,HouseBlockNode source,HouseBlockDefinition target,HouseBlockNode added)
        {
            if(source==null || owner.FindDefinition(source.definitionId) is not HouseBlockDefinition old || target.openPavilion!=old.openPavilion)return;
            foreach(var slot in target.MaterialSlots())
            {
                var from=old.MaterialSlots().FirstOrDefault(s=>s.id==slot.id);
                var material=from?.Resolve(source.MaterialId(slot.id));
                if(material!=null && slot.Choices.Any(c=>c.id==material.id))added.SetMaterial(slot.id,material.id);
                if(source.surfaceColors.TryGetValue(slot.id,out var color))added.surfaceColors[slot.id]=color;
            }
        }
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
                view.floorIndex=block.floorIndex;
                view.Sync(new HouseBlockNode{floorIndex=block.floorIndex,footprint=block.footprint,
                    frontEave=replacement.defaultEave,backEave=replacement.defaultEave});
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
                block.floorIndex==source.floorIndex+1 && Vector2.SqrMagnitude(new Vector2(block.transform.position.x-position.x,block.transform.position.z-position.z))<.0001f);
        }

        public static string AddUpperFloor(IslandBuildingEditor owner,string houseId,string sourceId,HouseBlockDefinition plain)
        {
            var document=owner.Session.Document;
            var source=document.Require(sourceId) as HouseBlockNode;
            var house=document.Require(houseId) as HouseNode;
            var definition=source!=null?owner.FindDefinition(source.definitionId) as HouseBlockDefinition:null;
            if(source==null||house==null||source.parentId!=houseId||!definition||!definition.SupportsUpperFloor)
                throw new InvalidOperationException(GameText.Get("HouseStructureOperations.AddUpperFloor.message"));
            if(!plain||!plain.flatRoof)throw new InvalidOperationException("普通平顶体块未配置。");
            var previous=definition;var next=plain;
            var size=new Vector3(previous.width*source.dimensions.x/next.width,previous.wallHeight*source.dimensions.y/next.wallHeight,previous.depth*source.dimensions.z/next.depth);
            var position=UpperPosition(source,previous,next);
            int floor=source.floorIndex+1;
            var peer=document.Children(houseId).OfType<HouseBlockNode>().FirstOrDefault(b=>b.floorIndex==floor);
            if(peer!=null)position.y=peer.GroundY-plain.wallBase*size.y*source.transform.scale;
            if(ExistingUpperFloor(document,source,previous,next)!=null)
                throw new InvalidOperationException(GameText.Get("HouseStructureOperations.AddUpperFloor.message2"));
            string created=Guid.NewGuid().ToString("N");
            owner.Session.Execute(GameText.Get("HouseStructureOperations.AddUpperFloor"),doc=>
            {
                var added=new HouseBlockNode{id=created,parentId=houseId,definitionId=plain.id,footprint=(Vector2[])source.footprint?.Clone(),roofMaterialId=plain.RoofMaterial(null)?.id,floorIndex=floor,dimensions=size,frontEave=plain.defaultEave,backEave=plain.defaultEave,transform=new NodeTransform{position=position,yaw=source.transform.yaw,scale=source.transform.scale}};
                InheritFinishes(owner,source,plain,added);
                plain.AddBlock(doc,added);
                if(!doc.Children(houseId).OfType<HouseFloorNode>().Any(f=>f.index==floor))
                    doc.nodes.Add(new HouseFloorNode{id=Guid.NewGuid().ToString("N"),parentId=houseId,index=floor,elevation=(position.y+plain.wallBase*size.y*source.transform.scale-house.transform.position.y)/house.transform.scale});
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
            float scaleY=block.transform.scale;
            float ground=block.GroundY+(position.y-block.transform.position.y);
            if(block.floorIndex>0)ground=block.GroundY;
            var houseNode=(HouseNode)owner.Session.Document.Require(block.parentId);
            int span=Mathf.Max(1,definition.frameSections.Length);
            float totalHeight=definition.DefaultHeight;
            float? nextGround=HouseBlockDefinition.LevelGround(owner.Session.Document,houseNode,block.floorIndex+span);
            if(nextGround.HasValue)
            {
                ground=Mathf.Min(ground,nextGround.Value-totalHeight*.1f*scaleY);
                size.y=Mathf.Min(size.y,(nextGround.Value-ground)/(totalHeight*scaleY));
            }
            if(span>1 && HouseBlockDefinition.LevelGround(owner.Session.Document,houseNode,block.floorIndex+span-1) is float loft)
            {
                ground=Mathf.Min(ground,loft-.1f*scaleY);
                size.y=Mathf.Max(size.y,(loft-ground+.1f*scaleY)/(totalHeight*scaleY));
            }
            float groundDelta=ground-block.GroundY;
            position.y=ground-definition.wallBase*size.y*scaleY;
            var baseView=definition;var baseSize=new Vector3(baseView.width,baseView.DefaultHeight,baseView.depth);
            var scale=block.transform.scale;var oldSize=Vector3.Scale(baseSize,block.dimensions)*scale;
            var newSize=Vector3.Scale(baseSize,size)*scale;
            var changes=new System.Collections.Generic.List<(string id,Vector3 position,float yaw,bool remove)>();
            if(manageFixtures)
            foreach(var item in owner.Session.Document.nodes.OfType<ItemNode>())
            {
                if(!owner.TryGetNodeObject(item.id,out var obj))continue;
                var source=obj.GetComponentsInChildren<RuntimeNegativeSpace>(true).FirstOrDefault(x=>x.Target&&x.Target.transform.IsChildOf(blockRoot.transform));if(!source||!source.volume)continue;
                var box=source.volume;var center=box.transform.TransformPoint(box.center);var local=Quaternion.Inverse(before)*(center-block.GroundPosition);
                var normal=Quaternion.Inverse(before)*box.transform.forward;bool wallX=Mathf.Abs(normal.x)>Mathf.Abs(normal.z);
                float halfTangent=0,top=float.NegativeInfinity;
                for(int i=0;i<8;i++)
                {
                    var corner=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var relative=Quaternion.Inverse(before)*(box.transform.TransformPoint(corner)-center);
                    halfTangent=Mathf.Max(halfTangent,Mathf.Abs(wallX?relative.z:relative.x));top=Mathf.Max(top,local.y+relative.y);
                }
                float halfWall=(wallX?newSize.z:newSize.x)*.5f;
                bool remove=halfTangent>halfWall+.001f||top>newSize.y+.001f;
                if(wallX){local.x+=Mathf.Sign(local.x)*(newSize.x-oldSize.x)*.5f;local.z=Mathf.Clamp(local.z,-halfWall+halfTangent,halfWall-halfTangent);}
                else{local.z+=Mathf.Sign(local.z)*(newSize.z-oldSize.z)*.5f;local.x=Mathf.Clamp(local.x,-halfWall+halfTangent,halfWall-halfTangent);}
                var nextCenter=new Vector3(position.x,ground,position.z)+after*local;var rotate=after*Quaternion.Inverse(before);
                changes.Add((item.id,nextCenter+rotate*(item.transform.position-center),Mathf.Repeat(item.transform.yaw+yaw-block.transform.yaw,360),remove));
            }
            owner.Session.Transaction(GameText.Get("HouseStructureOperations.ApplyTransform"),()=>
            {
                foreach(var change in changes)
                {
                    if(change.remove)owner.Layout.Remove(change.id);
                    else{var pose=owner.Session.Document.World(change.id);owner.Session.SetPose(change.id,new WorldPose(change.position,change.yaw,pose.Scale));}
                }
                owner.Session.Execute(GameText.Get("HouseStructureOperations.ApplyTransform.2"),doc=>
                {
                    var node=(HouseBlockNode)doc.Require(id);
                    foreach(var other in doc.Children(node.parentId).OfType<HouseBlockNode>().Where(other=>other.floorIndex==node.floorIndex&&other.id!=node.id))
                        other.transform.position+=Vector3.up*groundDelta;
                    node.transform.position=position;
                    node.transform.yaw=Mathf.Repeat(yaw,360);
                    node.dimensions=size;
                    var house=doc.Find(node.parentId) as HouseNode;
                    var floor=doc.Children(node.parentId).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==node.floorIndex);
                    if(house!=null&&floor!=null&&Mathf.Abs(groundDelta)>.00001f)
                    {
                        floor.elevation+=groundDelta/house.transform.scale;
                        foreach(var child in doc.ItemsIn(floor.id))
                            if(!changes.Any(change=>change.id==child.id))child.transform.position+=Vector3.up*groundDelta;
                    }
                });
            });
        }
    }
}
