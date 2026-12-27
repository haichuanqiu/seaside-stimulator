using PearlTide.Model.Buildings;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Only the construction adapter knows the catalog keys and logical parents.
    internal static class ServiceBinding
    {
        internal static string CatalogId(ShoreRole role)=>role switch {
                ShoreRole.Pier => ArrivalDockDefinition.ItemId,
                ShoreRole.Reception => "reception-center",
                ShoreRole.Suite => "sea-house",
                ShoreRole.Home => "starter-cottage",
                ShoreRole.Walkway => "boardwalk-open",
                _ => throw new System.ArgumentOutOfRangeException(nameof(role))
            };

        internal static void Attach(GameObject root,BuildingNode node)
        {
            if(node is ItemNode item && item.itemId is "bed" or "bed-blue")
            {
                root.AddComponent<ShoreServicePoint>().BindBed(node.id);
                return;
            }
            ShoreRole role;
            if(ArrivalDockDefinition.IsDock(node))role=ShoreRole.Pier;
            else if(node is HouseNode house)
            {
                switch(house.definitionId)
                {
                    case "reception-center":role=ShoreRole.Reception;break;
                    case "sea-house":
                    case "sea-house-open":role=ShoreRole.Suite;break;
                    case "starter-cottage":role=ShoreRole.Home;break;
                    default:return;
                }
            }
            else return;
            root.AddComponent<ShoreServicePoint>().Bind(node.id,role,
                role==ShoreRole.Reception?new Vector3(2.84f,.24f,-.95f):Vector3.zero);
        }

        internal static void Connect(ShoreServicePoint point,BuildingNode node,BuildingDocument doc,
            Dictionary<string,GameObject> views)
        {
            if(!point.IsBed)return;
            var parent=doc.Find(node.parentId);
            while(parent!=null && parent is not HouseNode)parent=doc.Find(parent.parentId);
            point.Room=parent!=null && views.TryGetValue(parent.id,out var go)
                ?go.GetComponent<ShoreServicePoint>():null;
        }
    }
}
