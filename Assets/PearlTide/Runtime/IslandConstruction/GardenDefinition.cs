using System;
using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class GardenDefinition : BuildingItemDefinition
    {
        public int stock;
        public bool marine;
        public override bool SubmergedPlacement => marine;
        public override bool CanReplaceWith(BuildingDefinition other)=>false;
        public string SiteHint=>marine?"请选择较深且平缓的海底":"请在干燥的沙地上种植";
    }

    // All edits, including duplication and group moves, use normal construction commands.
    internal sealed class GardenPlacement
    {
        readonly IslandBuildingEditor editor;
        readonly Dictionary<int,int> used=new();
        readonly List<(Vector3 point,float radius)> sites=new();
        internal GardenPlacement(IslandBuildingEditor owner)=>editor=owner;
        internal IGardenStock Stock=>editor.ShorePlan as IGardenStock;

        internal void Validate(BuildingDocument layout)
        {
            if(Stock==null || editor.TransientLayout)return;
            used.Clear();
            sites.Clear();
            foreach(var node in layout.nodes)
            {
                if(node is not ItemNode item || editor.catalog.FindDefinition(item.itemId) is not GardenDefinition def)continue;
                var p=item.transform.position;
                var before=editor.Session?.Document.Find(item.id) as ItemNode;
                bool moved=before==null || before.itemId!=item.itemId || before.transform.position!=p;
                if(moved && (!Stock.Suitable(def.stock,ref p) || Mathf.Abs(p.y-item.transform.position.y)>.25f))
                    throw new InvalidOperationException(def.SiteHint);
                float radius=def.Footprint(Vector3.one).x*.5f;
                foreach(var other in sites)
                    if((other.point-p).sqrMagnitude<Mathf.Pow(radius+other.radius,2))
                        throw new InvalidOperationException("种植位置已被占用");
                sites.Add((p,radius));
                used.TryGetValue(def.stock,out int count);
                used[def.stock]=count+1;
                if(count+1>Stock.Capacity(def.stock))throw new InvalidOperationException("背包数量不足");
            }
        }
    }
}
