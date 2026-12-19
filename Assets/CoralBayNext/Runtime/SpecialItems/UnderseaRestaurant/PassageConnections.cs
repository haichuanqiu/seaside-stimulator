using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public static class PassageConnections
    {
        public static void Resolve(BuildingDocument before,BuildingDocument candidate,Func<BuildingNode,BuildingDefinition> definition)
        {
            DriveHosts(before,candidate,definition);
            AlignEntrances(before,candidate,definition);
        }

        static bool LandingInlet(ItemNode room,Func<BuildingNode,BuildingDefinition> definition,out Vector3 inlet)
        {
            var def=definition(room) as BuildingItemDefinition;
            if(def is UnderwaterBuildingDefinition water){inlet=water.entranceLocal;return true;}
            var socket=def && def.prefab ? def.prefab.GetComponentsInChildren<IslandAnchorSocket>(true).FirstOrDefault(s=>s.anchorId=="entrance") : null;
            inlet=socket ? def.prefab.transform.InverseTransformPoint(socket.transform.position) : Vector3.zero;
            return socket;
        }

        static bool PoseChanged(SpatialNode node,SpatialNode old) =>
            node.transform.position!=old.transform.position || !Mathf.Approximately(node.transform.yaw,old.transform.yaw);

        static void DriveHosts(BuildingDocument before,BuildingDocument doc,Func<BuildingNode,BuildingDefinition> definition)
        {
            var driven=new HashSet<string>();
            foreach(var deck in doc.nodes.OfType<BoardwalkNode>().Where(n=>!n.IsRailing))
            {
                if(before.Find(deck.id) is not BoardwalkNode old || !PoseChanged(deck,old))continue;
                float yaw=deck.transform.yaw-old.transform.yaw;
                var turn=Quaternion.Euler(0,yaw,0);
                foreach(var point in deck.points)
                {
                    if(point.target is not {anchor:"socket"} link || doc.Find(link.targetId) is not ItemNode host ||
                        definition(host)?.edgeProvider is not PassageLandings || before.Find(host.id) is not ItemNode prior ||
                        PoseChanged(host,prior) || !driven.Add(host.id))continue;
                    doc.SetWorld(host.id,new WorldPose(deck.transform.position+turn*(prior.transform.position-old.transform.position),
                        prior.transform.yaw+yaw,host.transform.scale));
                }
            }
            foreach(var room in doc.nodes.OfType<ItemNode>())
            {
                if(room.Get<PassageLandingLink>()==null || before.Find(room.id) is not ItemNode old || !PoseChanged(room,old) ||
                    doc.Find(room.Get<PassageLandingLink>().hostId) is not ItemNode host || before.Find(host.id) is not ItemNode prior ||
                    PoseChanged(host,prior) || definition(host)?.edgeProvider is not PassageLandings landings ||
                    !LandingInlet(room,definition,out var entranceLocal) || !driven.Add(host.id))continue;
                float yaw=prior.transform.yaw+Mathf.DeltaAngle(old.transform.yaw,room.transform.yaw);
                var inlet=room.transform.position+Quaternion.Euler(0,room.transform.yaw,0)*(Vector3.Scale(room.dimensions,entranceLocal)*room.transform.scale);
                var offset=Vector3.Scale(host.dimensions,room.Get<PassageLandingLink>().key=="upper"?landings.upper:landings.lower)*host.transform.scale;
                doc.SetWorld(host.id,new WorldPose(inlet-Quaternion.Euler(0,yaw,0)*offset,yaw,host.transform.scale));
            }
        }

        static void AlignEntrances(BuildingDocument before,BuildingDocument doc,Func<BuildingNode,BuildingDefinition> definition)
        {
            foreach (var room in doc.nodes.OfType<ItemNode>())
            {
                if (room.Get<PassageLandingLink>() == null || doc.Find(room.Get<PassageLandingLink>().hostId) is not ItemNode host ||
                    definition(host)?.edgeProvider is not PassageLandings landings ||
                    !LandingInlet(room,definition,out var entranceLocal)) continue;
                var yaw = Mathf.Repeat(host.transform.yaw+(room.Get<PassageLandingLink>().key=="upper" ? 180f : 0f),360f);
                if(before.Find(room.id) is ItemNode old && old.Get<PassageLandingLink>()?.hostId==host.id && old.Get<PassageLandingLink>().key==room.Get<PassageLandingLink>().key &&
                    before.Find(host.id) is ItemNode oldHost)
                    yaw=PoseChanged(room,old) ? room.transform.yaw :
                        Mathf.Repeat(old.transform.yaw+Mathf.DeltaAngle(oldHost.transform.yaw,host.transform.yaw),360f);
                var rotation = Quaternion.Euler(0,yaw,0);
                var offset = Vector3.Scale(room.dimensions,entranceLocal)*room.transform.scale;
                var position = landings.Position(host,room.Get<PassageLandingLink>().key) - rotation*offset;
                if (room.transform.position != position || !Mathf.Approximately(room.transform.yaw,yaw))
                {
                    if(doc.Find(room.parentId) is AreaLayerNode layer)
                    {
                        float angle=yaw-room.transform.yaw;
                        var center=doc.Center(layer.parentId);
                        var target=position+Quaternion.Euler(0,angle,0)*(center-room.transform.position);
                        doc.TransformGroup(layer.parentId,target,angle,1);
                    }
                    else doc.SetWorld(room.id,new WorldPose(position,yaw,room.transform.scale));
                }
            }
        }
    }
}
