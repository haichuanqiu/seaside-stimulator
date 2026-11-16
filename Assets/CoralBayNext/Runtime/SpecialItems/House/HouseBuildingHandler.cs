using UnityEngine.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Model;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class HouseBuildingHandler : SpecialBuildingHandler
    {
        public HouseDefinition houseDefinition;
        public HouseFloorNavigation houseNavigation;
        readonly HashSet<string> cutFixtures=new HashSet<string>();
        int cutOriginRevision=-1;
        void OnEnable(){HouseWallFixtureClip.FixtureCut+=OnFixtureCut;}
        void OnDisable(){HouseWallFixtureClip.FixtureCut-=OnFixtureCut;cutFixtures.Clear();cutOriginRevision=-1;}
        void OnFixtureCut(HouseWallFixtureClip fixture)
        {
            if(!Owner||!Owner.IsEditing||Owner.HasActivePreview||Owner.Session==null||UI is HouseEditorUI ui&&ui.HasActivePreview)return;
            var itemView=fixture.GetComponentInParent<NodeView>();var cutter=fixture.GetComponent<RuntimeNegativeSpace>();
            var wallView=cutter&&cutter.Target?cutter.Target.GetComponentInParent<NodeView>():null;
            var item=itemView?Owner.Session.Document.Find(itemView.Id) as ItemNode:null;
            var block=wallView?Owner.Session.Document.Find(wallView.Id) as HouseBlockNode:null;
            if(item==null||block==null||!(Owner.Session.Document.Find(block.parentId) is HouseNode)||!Owner.Session.Document.IsInside(item.id,block.parentId))return;
            if(!Owner.TryGetNodeObject(item.id,out var owned)||!fixture.transform.IsChildOf(owned.transform))return;
            if(cutFixtures.Count==0)cutOriginRevision=Owner.Session.LastEditFrame==Time.frameCount?Owner.Session.Revision:-1;
            else if(cutOriginRevision!=Owner.Session.Revision)cutOriginRevision=-1;
            cutFixtures.Add(item.id);
        }
        void Update()
        {
            if(cutFixtures.Count==0)return;
            var ids=new HashSet<string>(cutFixtures);cutFixtures.Clear();int origin=cutOriginRevision;cutOriginRevision=-1;
            if(!Owner||!Owner.IsEditing||Owner.Session==null)return;
            try
            {
                if(UI is HouseEditorUI houseUI)houseUI.CacheClippedFixtures(ids);
                Owner.Session.ExecuteAutomatic("移除被房间裁切的门窗",doc=>
                {
                    bool changed;do{changed=false;foreach(var node in doc.nodes)if(ids.Contains(node.parentId??"")&&ids.Add(node.id))changed=true;}while(changed);
                    doc.nodes.RemoveAll(node=>ids.Contains(node.id));
                },origin);
                Owner.status.text="已移除被房间裁切的门窗，请保存布局。";
            }
            catch(Exception error){Debug.LogException(error,this);Owner.status.text=error.Message;}
        }
        public override void PrepareSave(BuildingDocument document)
        {
            foreach(var house in document.nodes.OfType<HouseNode>())
            {
                house.wallAttachments.Clear();
                foreach(var item in document.nodes.OfType<ItemNode>().Where(n=>document.IsInside(n.id,house.id)))
                {
                    if(!Owner.TryGetNodeObject(item.id,out var itemObject))continue;
                    foreach(var source in itemObject.GetComponentsInChildren<RuntimeNegativeSpace>(true))
                    {
                        var surface=source.Target;if(!surface)continue;
                        var part=surface.GetComponent<HouseVisualPart>();
                        var node=surface.GetComponentInParent<NodeView>();
                        var block=node?document.Find(node.Id) as HouseBlockNode:null;
                        if(!part||part.kind!=HouseVisualPartKind.Wall||block==null||block.parentId!=house.id)continue;
                        var view=surface.GetComponentInParent<HouseBlockView>();if(!view)continue;
                        var local=view.transform.InverseTransformPoint(surface.transform.position);
                        var wall=Mathf.Abs(local.x)/Mathf.Max(.001f,view.width)>Mathf.Abs(local.z)/Mathf.Max(.001f,view.depth)
                            ?(local.x<0?"west":"east"):(local.z<0?"south":"north");
                        if(!house.wallAttachments.Any(a=>a.itemId==item.id&&a.blockId==block.id&&a.wall==wall))
                            house.wallAttachments.Add(new HouseWallAttachment{itemId=item.id,blockId=block.id,wall=wall});
                    }
                }
            }
        }
        public void RefreshFloorCuts(string houseId,int floorIndex)
        {
            if(Owner.Session==null)return;
            foreach(var floor in Owner.Session.Document.Children(houseId).OfType<HouseFloorNode>().Where(f=>f.index==floorIndex||f.index==HouseFloorNode.OutdoorIndex))
                foreach(var node in Owner.Session.Document.nodes.Where(n=>Owner.Session.Document.IsInside(n.id,floor.id)))
                    if(Owner.TryGetNodeObject(node.id,out var obj)&&obj)foreach(var source in obj.GetComponentsInChildren<RuntimeNegativeSpace>(true))source.RefreshTarget();
            Owner.RefreshNegativeSpaces();
        }
        public IEnumerable<HouseDefinition> Houses=>Owner.catalog.Creatable.OfType<HouseDefinition>();
        public HouseDefinition Find(string id)=>Owner.catalog.FindDefinition(id) as HouseDefinition;
        public override string DefinitionId=>houseDefinition?houseDefinition.id:null;
        public override bool SupportsDefinition(string id)=>Find(id);
        public override Sprite Icon=>houseDefinition?houseDefinition.icon:null;
        public override bool AllowsContent=>true;
        public override bool IsEditing=>UI is HouseEditorUI ui&&ui.BuildingMode;
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>parent is HouseFloorNode&&!(child is HouseNode)&&!(child is HouseFloorNode);
        public override bool CanAddChildren(BuildingNode node)=>node is HouseFloorNode;
        public override bool IsContainer(BuildingNode node)=>node is HouseNode||node is HouseFloorNode;
        public override bool CanOpenInventory(BuildingNode node)=>!(node is HouseNode);
        public override bool ShowProperties(BuildingNode node)=>!(node is HouseFloorNode);
        public override bool AllowScale(BuildingNode node)=>!(node is HouseNode);
        public override bool ShowTransformHandles(BuildingNode node)=>!(node is HouseNode);
        public override string RedirectSelection(BuildingNode node,BuildingDocument document)
        {
            if(!(document.Find(node.parentId) is HouseNode house))return node.id;
            if(node is HouseBlockNode)return house.id;
            return node is ItemNode item&&Owner.catalog.Find(item.itemId) is BuildingItemDefinition definition&&definition.HasTag("structure")?house.id:node.id;
        }
        public override void RefreshContext(BuildingNode selected,BuildingNode ancestor){if(houseNavigation&&houseNavigation.bar)houseNavigation.RefreshContext();if(UI is HouseEditorUI ui)ui.RefreshBuildingMode();}
        public override bool PreparePlacement(string definitionId,BuildingNode selected,ref string parentId)
        {
            if(selected is HouseNode){Owner.status.text="请先选择房屋楼层。";return false;}
            if(string.IsNullOrEmpty(parentId)&&houseNavigation)parentId=houseNavigation.ActiveFloorId??"";
            for(var p=Owner.Session.Document.Find(parentId);p!=null;p=Owner.Session.Document.Find(p.parentId))
                if(p is HouseFloorNode floor){if(Find(definitionId)){Owner.status.text="房屋楼层不能嵌套房屋。";return false;}if(houseNavigation)houseNavigation.Switch(floor.index);break;}
            return true;
        }
        public override bool TryResolvePlacement(BuildingDefinition definition,string parentId,RaycastHit hit,ref Vector3 position,ref float yaw,out string reason)=>
            HouseWallPlacement.TryResolve(Owner,definition,parentId,hit,ref position,ref yaw,out reason);
        public override bool TryGetDragPlane(BuildingNode node,Transform target,out Plane plane)
        {
            plane=default;
            if(!(node is ItemNode item)||!Owner.catalog.Find(item.itemId)||!Owner.catalog.Find(item.itemId).HasTag("wall-mounted")||!HouseWallPlacement.TryFindWall(Owner,item,target,out var wall))return false;
            var box=wall.GetComponent<BoxCollider>();var normal=wall.transform.TransformDirection(wall.outwardNormal).normalized;
            plane=new Plane(normal,wall.transform.TransformPoint(box.center));return true;
        }
        public override bool ConstrainManipulation(BuildingNode node,Transform target)
        {
            if(!(node is ItemNode item))return true;
            var definition=Owner.catalog.Find(item.itemId);
            return !definition||!definition.HasTag("wall-mounted")||HouseWallPlacement.ClampExisting(Owner,item,target);
        }
        public override void CloseEditor(){if(UI is HouseEditorUI ui)ui.EndBuildingMode();if(houseNavigation)houseNavigation.ResetContext();}
        public override void ValidateConfiguration(){if(!houseDefinition||!houseDefinition.contentPrefab||!houseDefinition.contentPrefab.GetComponent<HouseView>())throw new InvalidOperationException("房屋定义或预制体缺失。");HouseAssembly.Read(houseDefinition);}
        public override bool ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose){HouseDocumentOperations.Transform(document,node.id,pose);return true;}
        public override bool Supports(BuildingNode node)=>node is HouseNode;
        public override string NodeDefinitionId(BuildingNode node)=>node is HouseNode house?house.definitionId:"";
        public override void CreateView(BuildingNode node,GameObject root){if(node is HouseNode house)Instantiate(Find(house.definitionId).contentPrefab,root.transform,false);}
        public override Transform ChildParent(BuildingNode node,GameObject root)=>node is HouseNode?root.GetComponentInChildren<HouseView>(true).transform:root.transform;

        string Build(BuildingDocument document,HouseDefinition definition,HouseAssembly assembly,string parentId,Vector3 position,Quaternion rotation,out string entranceId)
        {
            string id=Guid.NewGuid().ToString("N"),floorId=Guid.NewGuid().ToString("N"),outdoorId=Guid.NewGuid().ToString("N");entranceId=null;
            document.nodes.Add(new HouseNode{id=id,parentId=parentId,name=definition.displayName,definitionId=definition.id,transform=new NodeTransform{position=position,yaw=rotation.eulerAngles.y}});
            document.nodes.Add(new HouseFloorNode{id=floorId,parentId=id,name="1层",index=0,elevation=definition.firstFloorElevation});
            document.nodes.Add(new HouseFloorNode{id=outdoorId,parentId=id,name="室外",index=-1,elevation=0});
            document.nodes.Add(new HouseFloorNode{id=Guid.NewGuid().ToString("N"),parentId=id,name="屋顶层",index=HouseFloorNode.RoofIndex,elevation=definition.roofElevation});
            foreach(var part in assembly.structure)
            {
                var asset=Owner.FindDefinition(part.definitionId);
                SpatialNode node;
                if(asset is HouseBlockDefinition block)
                    node=new HouseBlockNode{definitionId=block.id,frontEave=block.defaultEave,backEave=block.defaultEave};
                else if(asset is BuildingItemDefinition item&&item.prefab)
                    node=new ItemNode{itemId=item.id};
                else throw new InvalidOperationException("Unknown house structure definition: "+part.definitionId);
                node.id=Guid.NewGuid().ToString("N");node.parentId=id;node.name=asset.displayName;
                node.transform=new NodeTransform{position=position+rotation*part.position,yaw=rotation.eulerAngles.y+part.yaw,scale=part.scale};
                document.nodes.Add(node);
            }
            foreach(var part in assembly.parts)
            {
                var item=Owner.catalog.Find(part.itemId);if(!item||!item.prefab)throw new InvalidOperationException("房屋组合物品定义不存在："+part.itemId);
                string partId=Guid.NewGuid().ToString("N"); var targetFloor=document.Children(id).OfType<HouseFloorNode>().SingleOrDefault(f=>f.index==part.floorIndex);if(targetFloor==null)throw new InvalidOperationException("House assembly floor not found: "+part.floorIndex);
                document.nodes.Add(new ItemNode{id=partId,parentId=targetFloor.id,name=item.displayName,itemId=item.id,transform=new NodeTransform{position=position+rotation*part.position,yaw=rotation.eulerAngles.y+part.yaw,scale=part.scale}});
                if(!string.IsNullOrEmpty(part.entranceAnchorId))entranceId=partId;
            }
            return id;
        }
        public override string Create(BuildingSession session,string definitionId,string parentId,Vector3 position)
        {
            var definition=Find(definitionId)??throw new InvalidOperationException("找不到房屋定义。");var assembly=HouseAssembly.Read(definition);string id=null;
            session.Execute("放置房屋",document=>{id=Build(document,definition,assembly,parentId,position,Quaternion.identity,out _);});return id;
        }
        public string CreateAtEndpoint(HouseDefinition definition,BoardwalkNode path,int index,Vector3 endpoint,Vector3 outward)
        {
            var assembly=HouseAssembly.Read(definition);var part=assembly.parts.SingleOrDefault(p=>!string.IsNullOrEmpty(p.entranceAnchorId));
            if(part==null)throw new InvalidOperationException("房屋组合未配置入口物品。");
            var item=Owner.catalog.Find(part.itemId);if(!item||!item.prefab)throw new InvalidOperationException("入口物品定义不存在。");
            var socket=item.prefab.GetComponentsInChildren<IslandAnchorSocket>(true).SingleOrDefault(s=>s.anchorId==part.entranceAnchorId);
            if(!socket)throw new InvalidOperationException("入口物品缺少指定端点。");
            outward.y=0;if(outward.sqrMagnitude<.00001f)throw new InvalidOperationException("栈道端点方向无效。");
            var localSocket=item.prefab.transform.InverseTransformPoint(socket.transform.position);
            var localRotation=Quaternion.Inverse(item.prefab.transform.rotation)*socket.transform.rotation;
            var partRotation=Quaternion.Euler(0,part.yaw,0);
            var entrancePosition=part.position+partRotation*(localSocket*part.scale);
            var entranceRotation=partRotation*localRotation;
            var rotation=Quaternion.LookRotation(-outward.normalized,Vector3.up)*Quaternion.Inverse(entranceRotation);
            var position=endpoint-rotation*entrancePosition;
            string id=null,pathId=path.id;
            Owner.Session.Execute("在栈道端点建造房屋",document=>
            {
                var target=(BoardwalkNode)document.Require(pathId);
                if(index!=0&&index!=target.points.Count-1)throw new InvalidOperationException("请选择栈道端点。");
                if(target.points[index].target!=null)throw new InvalidOperationException("该端点已经连接。");
                id=Build(document,definition,assembly,target.parentId,position,rotation,out var entranceId);
                target.points[index].target=new PathAnchorReference{targetId=entranceId,anchor="socket",pointId=part.entranceAnchorId};
            });
            return id;
        }
    }
}


