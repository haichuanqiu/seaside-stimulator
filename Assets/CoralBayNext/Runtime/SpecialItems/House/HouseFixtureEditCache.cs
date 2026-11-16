using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Editor-owned snapshots are never part of the building document or save data.
    public sealed class HouseFixtureEditCache
    {
        sealed class Entry
        {
            public ItemNode item;public BuildingNode[] children;public Vector3 center,itemOffset,oldSize;public float relativeYaw;public bool wallX;
        }
        readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
        public void Clear()=>entries.Clear();
        public void Capture(IslandBuildingEditor owner,HouseBlockNode block,IEnumerable<string> ids)
        {
            if(block==null||!owner.TryGetNodeObject(block.id,out var blockRoot))return;
            var definition=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;if(!definition||!definition.basePrefab)return;
            var view=definition.basePrefab;var inverse=Quaternion.Inverse(Quaternion.Euler(0,block.transform.yaw,0));
            var oldSize=Vector3.Scale(new Vector3(view.width,view.wallHeight,view.depth),block.dimensions)*block.transform.scale;
            foreach(var id in ids.Distinct())
            {
                if(entries.ContainsKey(id)||!(owner.Session.Document.Find(id) is ItemNode item)||!owner.TryGetNodeObject(id,out var root))continue;
                var source=root.GetComponentsInChildren<RuntimeNegativeSpace>(true).FirstOrDefault(s=>s&&s.volume&&s.Target&&s.Target.transform.IsChildOf(blockRoot.transform));
                if(!source)continue;
                var center=source.volume.transform.TransformPoint(source.volume.center);var direction=inverse*source.volume.transform.forward;
                entries[id]=new Entry{item=(ItemNode)item.Copy(),children=owner.Session.Document.nodes.Where(n=>n.id!=id&&owner.Session.Document.IsInside(n.id,id)).Select(n=>n.Copy()).ToArray(),center=inverse*(center-block.transform.position),itemOffset=inverse*(item.transform.position-center),oldSize=oldSize,relativeYaw=Mathf.DeltaAngle(block.transform.yaw,item.transform.yaw),wallX=Mathf.Abs(direction.x)>Mathf.Abs(direction.z)};
            }
        }
        public void Restore(IslandBuildingEditor owner,string blockId,bool preservePosition=false)
        {
            if(entries.Count==0||!(owner.Session.Document.Find(blockId) is HouseBlockNode block)||!owner.TryGetNodeObject(blockId,out var blockRoot))return;
            var definition=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;if(!definition||!definition.basePrefab)return;
            var house=blockRoot.GetComponentInParent<HouseView>();if(house)foreach(var connectivity in house.GetComponentsInChildren<HouseRoomConnectivity>(true))connectivity.RefreshNow();
            var view=definition.basePrefab;var size=Vector3.Scale(new Vector3(view.width,view.wallHeight,view.depth),block.dimensions)*block.transform.scale;
            var rotation=Quaternion.Euler(0,block.transform.yaw,0);var walls=blockRoot.GetComponentsInChildren<RuntimeCutSurface>(true).Where(s=>s.GetComponent<HouseVisualPart>()&&s.GetComponent<HouseVisualPart>().kind==HouseVisualPartKind.Wall).ToArray();
            var restored=new List<(Entry entry,Vector3 position)>();
            foreach(var pair in entries.ToArray())
            {
                var entry=pair.Value;if(owner.Session.Document.Find(pair.Key)!=null){entries.Remove(pair.Key);continue;}
                if(owner.Session.Document.Find(entry.item.parentId)==null)continue;
                var itemDefinition=owner.catalog.Find(entry.item.itemId);if(!itemDefinition||!itemDefinition.prefab)continue;
                var local=entry.center;
                if(!preservePosition){if(entry.wallX)local.x+=Mathf.Sign(local.x)*(size.x-entry.oldSize.x)*.5f;else local.z+=Mathf.Sign(local.z)*(size.z-entry.oldSize.z)*.5f;}
                var position=block.transform.position+rotation*(local+entry.itemOffset);
                var preview=UnityEngine.Object.Instantiate(itemDefinition.prefab);preview.SetActive(false);
                try
                {
                    preview.transform.SetPositionAndRotation(position,Quaternion.Euler(0,block.transform.yaw+entry.relativeYaw,0));preview.transform.localScale=entry.item.dimensions*entry.item.transform.scale;
                    var sources=preview.GetComponentsInChildren<RuntimeNegativeSpace>(true).Where(s=>s&&s.volume).ToArray();
                    if(sources.Length==0||!sources.All(s=>walls.Any(w=>w.SupportsOpening(s,true)&&!w.IntersectsRoomCut(s))))continue;
                    restored.Add((entry,position));
                }
                finally{if(Application.isPlaying)UnityEngine.Object.Destroy(preview);else UnityEngine.Object.DestroyImmediate(preview);}
            }
            if(restored.Count==0)return;
            int revision=owner.Session.Revision;
            owner.Session.ExecuteAutomatic("恢复门窗",doc=>{foreach(var result in restored){if(doc.Find(result.entry.item.id)!=null)continue;var item=(ItemNode)result.entry.item.Copy();item.transform.position=result.position;item.transform.yaw=Mathf.Repeat(block.transform.yaw+result.entry.relativeYaw,360);doc.nodes.Add(item);foreach(var child in result.entry.children)if(doc.Find(child.id)==null)doc.nodes.Add(child.Copy());}},revision);
            foreach(var result in restored)entries.Remove(result.entry.item.id);
        }
    }
}
