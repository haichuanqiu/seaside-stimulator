using System.Collections.Generic;
using UnityEngine;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        // The same catalog, pose solver, preview, undo and save as manual placement.
        static string CatalogId(ShoreRole role)=>role switch {
                ShoreRole.Pier => ArrivalDockDefinition.ItemId,
                ShoreRole.Reception => "reception-center",
                ShoreRole.Suite => "sea-house",
                ShoreRole.Home => "starter-cottage",
                ShoreRole.Walkway => "boardwalk-open",
                _ => throw new System.ArgumentOutOfRangeException(nameof(role))
            };

        internal void ShowPlan(ShoreRole role, Vector3 start)
        {
            BeginPlacement(CatalogId(role));
            if(!placing || role!=ShoreRole.Pier ||
                FindDefinition(placingId) is not ArrivalDockDefinition dock ||
                !sceneCamera.TryGetComponent<IslandOrbitCamera>(out var orbit))return;
            // Frame a valid approach near the walker. The cursor still decides the site.
            var world=content.GetComponentInParent<ArrivalIslandWorld>();
            if(!world || world.SeaSurface==null)return;
            start.y=world.SeaSurface.MeanSeaLevel;
            for(int distance=0;distance<=144;distance+=12)
                for(int heading=0;heading<(distance==0?1:12);heading++)
                {
                    var point=start+Quaternion.Euler(0,heading*30,0)*Vector3.back*distance;
                    if(!dock.CheckSite(world,point,0,out _))continue;
                    orbit.FrameFloor(new Bounds(point,new Vector3(44,3,36)),true);
                    return;
                }
        }

        // Publish service destinations only on handoff, never the editable document.
        internal void PublishServices(IShorePlan receiver)
        {
            if(receiver==null || Session==null || editing)return;
            foreach(ShoreRole role in System.Enum.GetValues(typeof(ShoreRole)))
                receiver.ServiceIcon(role,FindDefinition(CatalogId(role))?.icon);
            var doc=Session.Document;
            var services=new List<ShoreService>();
            var beds=new Dictionary<string,Vector3>();
            foreach(var n in doc.nodes)
            {
                if(n is not ItemNode item || item.itemId is not ("bed" or "bed-blue"))continue;
                var parent=doc.Find(n.parentId);
                while(parent!=null && parent is not HouseNode)parent=doc.Find(parent.parentId);
                if(parent!=null)beds.TryAdd(parent.id,doc.World(n.id).Position);
            }
            foreach(var n in doc.nodes)
            {
                ShoreRole role;
                Vector3 offset=Vector3.zero;
                if(ArrivalDockDefinition.IsDock(n))role=ShoreRole.Pier;
                else if(n is HouseNode house)
                {
                    switch(house.definitionId)
                    {
                        case "reception-center":role=ShoreRole.Reception;offset=new Vector3(2.84f,.24f,-.95f);break;
                        case "sea-house":
                        case "sea-house-open":
                            if(!beds.ContainsKey(n.id))continue;
                            role=ShoreRole.Suite;break;
                        case "starter-cottage":role=ShoreRole.Home;break;
                        default:continue;
                    }
                }
                else continue;
                var pose=doc.World(n.id);
                var at=pose.Position+Vector3.up*(role==ShoreRole.Pier?1.14f:.26f);
                var target=(role==ShoreRole.Suite || role==ShoreRole.Home) && beds.TryGetValue(n.id,out var bed)
                    ?bed:pose.Position+Quaternion.Euler(0,pose.Yaw,0)*offset;
                services.Add(new ShoreService(role,"service:"+n.id,at,pose.Yaw,target));
            }
            receiver.ReceiveServices(services.ToArray());
        }
    }
}
