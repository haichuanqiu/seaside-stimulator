using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // The prefab provides the placement preview. On placement its authored parts
    // become independent document nodes under one editable hierarchy.
    public sealed class FurnishedBuildingPreset : MonoBehaviour
    {
        [Serializable] public struct Part
        {
            public BuildingItemDefinition definition;
            public Transform instance;
            public AreaLayerKind layer;
        }
        public enum RootKind { Area, Passage, Pool }
        public RootKind rootKind;
        public Part[] parts;
        public Transform passagePart, lowerLandingPart, perimeterDeck;
        public IslandAnchorSocket entrance;
        public BezierStairDefinition stairDefinition;
        public Vector3[] stairPoints;
        public float stairWidth;
        public BoardwalkDefinition perimeterRail;
        public float diningRadius;

        void FitDiningDeck(BuildingDocument doc,ItemNode node,Part part,string layer)
        {
            var deck=part.instance.GetComponentInChildren<RuntimeCutSurface>().transform;
            var shape=PlatformOutline.Rectangle();
            var size=new Vector2(deck.lossyScale.x,deck.lossyScale.z);
            Vector2 Point(float degrees)
            {
                float angle=degrees*Mathf.Deg2Rad;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*diningRadius;
                var p=deck.InverseTransformPoint(part.instance.TransformPoint(radial));
                return new Vector2(p.x,p.z);
            }
            for(int side=0;side<4;side++)
                shape.Move(side,0,Point(-135+90*side),size);
            for(int side=0;side<4;side++)
            {
                int middle=shape.Split(side,0,.5f);
                shape.Move(side,middle,Point(-90+90*side),size);
            }
            node.RequirePart<OutlinePart>().shape =shape;
            foreach(var edge in part.definition.edgeProvider.Edges(doc,node,part.definition,null))
            {
                void Add(float from,float to)=>doc.nodes.Add(edge.Fit(perimeterRail,node.id,layer,new Vector2(from,to)));
                if(edge.Key=="side-0"){Add(0,.29f);Add(.71f,1);}
                else Add(0,1);
            }
        }

        internal string Place(BuildingDocument doc, BuildingItemDefinition definition, string parent,
            Vector3 position, float yaw, out string entranceId)
        {
            var rotation = Quaternion.Euler(0, yaw, 0);
            if(rootKind==RootKind.Pool)
            {
                var basin=new ItemNode{id=Guid.NewGuid().ToString("N"),parentId=parent??"",itemId=PoolAssembly.Basin,
                    transform=new NodeTransform{position=position,yaw=yaw}};
                doc.nodes.Add(basin);
                PoolAssembly.Split(doc,basin,Guid.NewGuid().ToString("N"));
                entranceId=null;
                return basin.id;
            }
            AreaNode area=null;
            string parentId=parent ?? "";
            string structureId=parentId, furnishingsId=null, outdoorsId=null;
            if (rootKind==RootKind.Area)
            {
                area=new AreaNode {id=Guid.NewGuid().ToString("N"),parentId=parentId,
                    presetId=definition.id,shortcutTags=definition.shortcutTags,heading=yaw};
                doc.nodes.Add(area);
                structureId=area.AddLayer(doc,AreaLayerKind.Structure).id;
                furnishingsId=area.AddLayer(doc,AreaLayerKind.Interior).id;
                outdoorsId=area.AddLayer(doc,AreaLayerKind.Exterior).id;
            }
            else if (!passagePart || parts.Length!=1 || parts[0].instance!=passagePart)
                throw new InvalidOperationException("廊道根预设必须指定廊道主体。");
            string passageId = null;
            ItemNode diningRoom = null;
            entranceId = null;
            foreach (var part in parts)
            {
                var instance = part.instance;
                var node = new ItemNode { id = Guid.NewGuid().ToString("N"), parentId = part.layer switch { AreaLayerKind.Interior => furnishingsId, AreaLayerKind.Exterior => outdoorsId, _ => structureId },
                    itemId = part.definition.id,
                    transform = new NodeTransform { position = position + rotation * transform.InverseTransformPoint(instance.position),
                        yaw = Mathf.Repeat(yaw + instance.eulerAngles.y - transform.eulerAngles.y, 360),
                        scale = instance.lossyScale.x / transform.lossyScale.x } };
                if (instance==lowerLandingPart) diningRoom = node;
                doc.nodes.Add(part.definition.Initialize(node));
                if(instance==perimeterDeck) FitDiningDeck(doc,node,part,node.parentId);
                if (instance==passagePart)
                {
                    passageId=node.id;
                    node.parentId=parent??"";
                }
                if (entrance && entrance.transform.IsChildOf(instance)) entranceId = node.id;
            }
            if (passageId != null && diningRoom != null)
            {
                diningRoom.AddPart(new PassageLandingLink(passageId,"lower"));
            }
            if (entrance && entranceId == null) throw new InvalidOperationException("The registered entrance must belong to an assembly part.");
            if (stairDefinition)
            {
                var origin = stairPoints[0];
                var stair = new BezierStairNode { id = Guid.NewGuid().ToString("N"), parentId = passageId ?? structureId,
                    width = stairWidth,
                    transform = new NodeTransform { position = position + rotation * origin, yaw = yaw } };
                stair.path.SetControlPoints(Array.ConvertAll(stairPoints, point => point - origin));
                if (passageId != null)
                {
                    stair.startAnchor = new StairEdgeAnchor { hostId = passageId, edgeKey = "lower" };
                    stair.endAnchor = new StairEdgeAnchor { hostId = passageId, edgeKey = "upper" };
                }
                doc.nodes.Add(stair);
            }
            return area?.id ?? passageId;
        }
    }
}




