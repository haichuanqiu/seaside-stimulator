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
        public override void CloseEditor(){if(UI is HouseEditorUI ui)ui.EndBuildingMode();if(houseNavigation)houseNavigation.ResetContext();}
        public override void ValidateConfiguration(){if(!houseDefinition||!houseDefinition.contentPrefab||!houseDefinition.contentPrefab.GetComponent<HouseView>())throw new InvalidOperationException("房屋定义或预制体缺失。");HouseAssembly.Read(houseDefinition);}
        public override bool ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose){document.TransformHouse(node.id,pose);return true;}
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


