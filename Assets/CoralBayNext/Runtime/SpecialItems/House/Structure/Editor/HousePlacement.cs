using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal static class HousePlacement
    {
        internal static string SurfaceFloor(BuildingDocument doc, BuildingNode node, Transform surface, RaycastHit hit)
        {
            var part = surface.GetComponentInParent<HouseVisualPart>();
            if (part && (node is HouseBlockNode || node is HouseNode))
            {
                string house = node is HouseNode ? node.id : node.parentId;
                var floor = doc.Children(house).OfType<HouseFloorNode>().FirstOrDefault(f => f.index == part.OwningFloorIndex);
                if (floor != null) return floor.id;
            }
            if (hit.collider)
            {
                var wallFloor = HouseWallPlacement.FloorAtWall(doc, hit);
                if (!string.IsNullOrEmpty(wallFloor)) return wallFloor;
            }
            return null;
        }

        internal static HouseFloorNode FloorForSupport(BuildingDocument doc,HouseNode house,BuildingNode support)
        {
            for(var n=support;n!=null;n=doc.Find(n.parentId))
            {
                if(n is HouseFloorNode floor && floor.parentId==house.id)return floor;
                if(n is HouseBlockNode block && block.parentId==house.id)
                    return doc.Children(house.id).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==block.floorIndex);
            }
            return null;
        }

        internal static HouseFloorNode StructureBookFloor(BuildingDocument doc,BuildingNode structure)
        {
            for (var parent = structure; parent != null; parent = doc.Find(parent.parentId))
            {
                if (parent is HouseFloorNode floor) return floor;
                if (parent is HouseNode)
                {
                    int level = structure is HouseBlockNode block ? block.floorIndex : HouseFloorNode.OutdoorIndex;
                    return doc.Children(parent.id).OfType<HouseFloorNode>().FirstOrDefault(f => f.index == level);
                }
            }
            return null;
        }

        internal static void CollectChangedRoomEdges(BuildingDocument before, string scope, Func<BuildingNode, BuildingDefinition> resolve, BuildingDocument candidate,HashSet<string> hosts)
        {
            foreach(var block in candidate.nodes.OfType<HouseBlockNode>().ToArray())
            {
                if(scope!=null && !candidate.IsInside(block.id,scope))continue;
                if(before.Find(block.id) is not HouseBlockNode old)continue;
                var from=old.footprint ?? HouseFootprint.Rectangle;
                var to=block.footprint ?? HouseFootprint.Rectangle;
                bool shapeChanged=!from.SequenceEqual(to);
                if(shapeChanged && from.Length!=to.Length && resolve(block) is HouseBlockDefinition type &&
                    type.edgeProvider is BalconyEdgeProvider balcony)
                    balcony.RemapEdges(candidate,old,block,type);
                if(shapeChanged || old.dimensions!=block.dimensions || old.leftExtension!=block.leftExtension || old.rightExtension!=block.rightExtension || old.frontEave!=block.frontEave ||
                    old.backEave!=block.backEave || old.transform.position!=block.transform.position ||
                    old.transform.yaw!=block.transform.yaw || old.transform.scale!=block.transform.scale)hosts.Add(block.id);
            }
        }
    }
}
