using System;
using UnityEngine;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    internal sealed class ShoalPlacement
    {
        readonly IslandBuildingEditor editor;
        internal IShoalStock Stock;
        internal ShoalPlacement(IslandBuildingEditor editor)=>this.editor=editor;

        internal const string NeedSea="请选开阔海水，避开岸边、泳池和立柱";
        internal static bool Pose(Ray ray,RaycastHit hit,GameObject world,out Vector3 point)
        {
            point=default;
            var sea=new Plane(Vector3.up,WalkWater.MeanSeaLevel*Vector3.up);
            if(!sea.Raycast(ray,out float range) || range>2000 || hit.collider && hit.distance<range-.05f)return false;
            point=ray.GetPoint(range);
            return ShoalWater.CanPlace(world.scene,point);
        }

        internal void ValidateSite(BuildingNode node)
        {
            if(node is not ItemNode item || editor.catalog.FindDefinition(item.itemId) is not ShoalDefinition def)return;
            if(editor.Session.Document.Find(item.id) is ItemNode old && old.itemId==item.itemId &&
                old.parentId==item.parentId && old.transform.position==item.transform.position)return;
            if(!string.IsNullOrEmpty(item.parentId) || !ShoalWater.CanPlace(editor.content.gameObject.scene,item.transform.position))
                throw new InvalidOperationException(NeedSea);
            item.transform.position.y=WalkWater.MeanSeaLevel;
            var reason=Restriction(def,item.id);
            if(reason!=null)throw new InvalidOperationException(reason);
        }

        internal string Restriction(ShoalDefinition def,string ignoreId=null)
        {
            if(Stock==null || editor.TransientLayout)return null;
            int used=0,total=0;
            foreach(var entry in editor.Session.Document.nodes)
            {
                if(entry is not ItemNode other || other.id==ignoreId || editor.catalog.FindDefinition(other.itemId) is not ShoalDefinition)continue;
                total++;
                if(other.itemId==def.id)used++;
            }
            if(total>=12)return "最多放游 12 群";
            if(used>=Stock.SchoolCapacity(def.species))
                return "鱼群已全部放游，请先在渔场合成";
            return null;
        }

        // Bulk copy and group edits may add multiple items in one command.
        internal void ValidateCount(BuildingDocument layout)
        {
            if(Stock==null || editor.TransientLayout)return;
            int a=0,b=0,c=0;
            foreach(var node in layout.nodes)
            {
                if(node is not ItemNode item || editor.catalog.FindDefinition(item.itemId) is not ShoalDefinition def)continue;
                int used=def.species==0?++a:def.species==1?++b:++c;
                if(used>Stock.SchoolCapacity(def.species) || a+b+c>12)
                    throw new InvalidOperationException("鱼群数量不足或超过 12 群");
            }
        }
    }
}
