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
            public string blockId; public int floor; public bool displaced;
        }
        readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>();
        public void Clear()=>entries.Clear();
        public void Capture(IslandBuildingEditor owner,HouseBlockNode block,IEnumerable<string> ids)
        {
            if(block==null||!owner.TryGetNodeObject(block.id,out var blockRoot))return;
            var definition=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;if(!definition)return;
            var view=definition;var inverse=Quaternion.Inverse(Quaternion.Euler(0,block.transform.yaw,0));
            var oldSize=Vector3.Scale(new Vector3(view.width,view.DefaultHeight,view.depth),block.dimensions)*block.transform.scale;
            foreach(var id in ids.Distinct())
            {
                if(entries.ContainsKey(id)||!(owner.Session.Document.Find(id) is ItemNode item)||!owner.TryGetNodeObject(id,out var root))continue;
                var definitionItem=owner.catalog.Find(item.itemId);
                if(!owner.Session.Document.IsInside(id,block.parentId)||!definitionItem||!(definitionItem.HasTag("wall-mounted")||definitionItem.HasTag("wall-lantern")))continue;
                var source=root.GetComponentsInChildren<RuntimeNegativeSpace>(true).FirstOrDefault(s=>s&&s.volume);
                if(source)
                {
                    if(source.Target&&!source.Target.transform.IsChildOf(blockRoot.transform))continue;
                    if(!source.Target&&!blockRoot.GetComponentsInChildren<RuntimeCutSurface>(true).Any(w=>
                        w.GetComponent<HouseVisualPart>() is HouseVisualPart part&&part.kind==HouseVisualPartKind.Wall&&w.SupportsOpening(source,true)))continue;
                }
                if(!source&&!definitionItem.HasTag("wall-lantern"))continue;
                var center=source?source.volume.transform.TransformPoint(source.volume.center):item.transform.position;
                var direction=inverse*(source?source.volume.transform.forward:Quaternion.Euler(0,item.transform.yaw,0)*Vector3.forward);
                if(!source)
                {
                    var relative=inverse*(center-block.GroundPosition);
                    bool acrossX=Mathf.Abs(direction.x)>Mathf.Abs(direction.z);
                    float gap=acrossX?Mathf.Abs(Mathf.Abs(relative.x)-oldSize.x*.5f):Mathf.Abs(Mathf.Abs(relative.z)-oldSize.z*.5f);
                    if(gap>.35f||relative.y<0||relative.y>oldSize.y+.3f||Mathf.Abs(acrossX?relative.z:relative.x)>(acrossX?oldSize.z:oldSize.x)*.5f)continue;
                }
                entries[id]=new Entry{item=(ItemNode)item.Copy(),children=owner.Session.Document.nodes.Where(n=>n.id!=id&&owner.Session.Document.IsInside(n.id,id)).Select(n=>n.Copy()).ToArray(),center=inverse*(center-block.GroundPosition),itemOffset=inverse*(item.transform.position-center),oldSize=oldSize,relativeYaw=Mathf.DeltaAngle(block.transform.yaw,item.transform.yaw),wallX=Mathf.Abs(direction.x)>Mathf.Abs(direction.z)};
                entries[id].blockId=block.id;entries[id].floor=block.floorIndex;
            }
        }
        public void Reframe(string blockId, int degrees)
        {
            var inverseTurn = Quaternion.Euler(0, -degrees, 0);
            foreach (var entry in entries.Values)
            {
                if (entry.blockId != blockId) continue;
                entry.center = inverseTurn * entry.center;
                entry.itemOffset = inverseTurn * entry.itemOffset;
                entry.relativeYaw -= degrees;
                entry.oldSize = new Vector3(entry.oldSize.z, entry.oldSize.y, entry.oldSize.x);
                entry.wallX = !entry.wallX;
            }
        }
        public void ReplaceBlock(string previous,string replacement)
        {
            foreach(var entry in entries.Values)if(entry.blockId==previous)entry.blockId=replacement;
        }
        public void RestoreFloor(IslandBuildingEditor owner,string houseId,int floor,bool includeUpperFloors=false)
        {
            var blocks=owner.Session.Document.Children(houseId).OfType<HouseBlockNode>().Where(b=>b.floorIndex==floor||(includeUpperFloors&&b.floorIndex>floor)).ToArray();
            RestoreBlocks(owner,blocks.Select(b=>b.id),false);
        }
        public void Restore(IslandBuildingEditor owner,string blockId,bool preservePosition=false)
            => RestoreBlocks(owner,new[]{blockId},preservePosition);

        void RestoreBlocks(IslandBuildingEditor owner,IEnumerable<string> blockIds,bool preservePosition)
        {
            if(entries.Count==0)return;
            var ids=blockIds.ToArray();
            if(ids.Length==0)return;
            if(owner.TryGetNodeObject(ids[0],out var root))
                root.GetComponentInParent<HouseRoomConnectivity>()?.RefreshFixtureOccupancy();
            var restored=new List<(Entry entry,Vector3 position,float yaw)>();
            var rejected=new List<Entry>();
            foreach(var id in ids)CollectRestorations(owner,id,preservePosition,restored,rejected);
            if(restored.Count==0&&rejected.Count==0)return;
            int revision=owner.Session.Revision;
            owner.Session.ExecuteAutomatic(GameText.Get("HouseFixtureEditCache.RestoreBlocks"),doc=>
            {
                var removed=doc.nodes.Where(n=>rejected.Any(e=>doc.IsInside(n.id,e.item.id))).ToArray();
                foreach(var node in removed)doc.nodes.Remove(node);
                foreach(var result in restored)
                {
                    var item=doc.Find(result.entry.item.id) as ItemNode;
                    if(item==null)
                    {
                        item=(ItemNode)result.entry.item.Copy();doc.nodes.Add(item);
                        foreach(var child in result.entry.children)if(doc.Find(child.id)==null)doc.nodes.Add(child.Copy());
                    }
                    item.transform.position=result.position;
                    item.transform.yaw=result.yaw;
                }
            },revision);
            foreach(var entry in rejected)entry.displaced=true;
            foreach(var result in restored)result.entry.displaced=false;
        }

        void CollectRestorations(IslandBuildingEditor owner,string blockId,bool preservePosition,
            List<(Entry entry,Vector3 position,float yaw)> restored,List<Entry> rejected)
        {
            if(entries.Count==0||!(owner.Session.Document.Find(blockId) is HouseBlockNode block)||!owner.TryGetNodeObject(blockId,out var blockRoot))return;
            var definition=owner.FindDefinition(block.definitionId) as HouseBlockDefinition;if(!definition)return;
            var view=definition;var size=Vector3.Scale(new Vector3(view.width,view.DefaultHeight,view.depth),block.dimensions)*block.transform.scale;
            var rotation=Quaternion.Euler(0,block.transform.yaw,0);var walls=blockRoot.GetComponentsInChildren<RuntimeCutSurface>(true).Where(s=>s.GetComponent<HouseVisualPart>()&&s.GetComponent<HouseVisualPart>().kind==HouseVisualPartKind.Wall).ToArray();
            foreach(var pair in entries.ToArray())
            {
                var entry=pair.Value;if(entry.floor!=block.floorIndex||entry.blockId!=blockId)continue;
                var current=owner.Session.Document.Find(pair.Key) as ItemNode;
                if(current==null&&!entry.displaced)continue;
                if(owner.Session.Document.Find(entry.item.parentId)==null)continue;
                var itemDefinition=owner.catalog.Find(entry.item.itemId);if(!itemDefinition||!itemDefinition.prefab)continue;
                bool partialWindow=itemDefinition.HasTag("window");
                var local=entry.center;
                if(!preservePosition){if(entry.wallX)local.x+=Mathf.Sign(local.x)*(size.x-entry.oldSize.x)*.5f;else local.z+=Mathf.Sign(local.z)*(size.z-entry.oldSize.z)*.5f;}
                var position=block.GroundPosition+rotation*(local+entry.itemOffset);
                var preview=UnityEngine.Object.Instantiate(itemDefinition.prefab);preview.SetActive(false);
                try
                {
                    preview.transform.SetPositionAndRotation(position,Quaternion.Euler(0,block.transform.yaw+entry.relativeYaw,0));var item=current ?? entry.item;
                    preview.transform.localScale=item.dimensions*item.transform.scale;
                    var window=preview.GetComponentInChildren<BezierWindow>(true);
                    if(window)window.ApplyItem(item);
                    var sources=preview.GetComponentsInChildren<RuntimeNegativeSpace>(true).Where(s=>s&&s.volume).ToArray();
                    bool Fits(RuntimeCutSurface wall)
                    {
                        if(sources.Length>0)return sources.All(s=>wall.SupportsOpening(s,true)&&!wall.IntersectsRoomCut(s));
                        var bounds=wall.GetComponent<BoxCollider>();
                        var min=Vector3.positiveInfinity;var max=Vector3.negativeInfinity;
                        foreach(var renderer in preview.GetComponentsInChildren<Renderer>(true))
                        {
                            var box=renderer.localBounds;
                            var matrix=wall.transform.worldToLocalMatrix*renderer.localToWorldMatrix;
                            for(int i=0;i<8;i++)
                            {
                                var p=matrix.MultiplyPoint3x4(box.center+Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                                min=Vector3.Min(min,p);max=Vector3.Max(max,p);
                            }
                        }
                        int axis=(int)wall.axis;
                        if(Mathf.Abs(wall.transform.InverseTransformPoint(position)[axis]-bounds.center[axis])>.35f)return false;
                        min[axis]=max[axis]=bounds.center[axis];
                        var low=bounds.center-bounds.size*.5f;var high=bounds.center+bounds.size*.5f;
                        for(int i=0;i<3;i++)if(min[i]<low[i]-.01f||max[i]>high[i]+.01f||min[i]>max[i])return false;
                        return !wall.IntersectsRoomCutBounds(min,max);
                    }
                    bool fits=partialWindow
                        ? blockRoot.GetComponentInParent<HouseView>().GetComponentsInChildren<RuntimeCutSurface>(true)
                            .Any(w=>w.GetComponent<HouseVisualPart>() is HouseVisualPart part && part.kind==HouseVisualPartKind.Wall &&
                                part.floorIndex==entry.floor && sources.Any(w.FitsWindowOpening))
                        : walls.Any(Fits);
                    // A small wall resize can put an otherwise valid opening just outside
                    // the wall. Seat it back inside before removing it from the document.
                    if(partialWindow && !fits && sources.Length==1)
                    {
                        var volume=sources[0].volume;
                        var preferred=position;
                        foreach(var wall in walls)
                        {
                            if(wall.axis==CutAxis.Y || !wall.TryGetComponent<BoxCollider>(out var box))continue;
                            var matrix=wall.transform.worldToLocalMatrix*volume.transform.localToWorldMatrix;
                            var center=matrix.MultiplyPoint3x4(volume.center);
                            int t=wall.axis==CutAxis.X?2:0;
                            var half=matrix.MultiplyVector(volume.size*.5f);
                            var limit=box.size*.5f;
                            limit[t]-=Mathf.Abs(half[t]);
                            limit.y-=Mathf.Abs(half.y);
                            if(limit[t]<0 || limit.y<0)continue;
                            var relative=center-box.center;
                            var shift=Vector3.zero;
                            shift[t]=Mathf.Clamp(relative[t],-limit[t],limit[t])-relative[t];
                            shift.y=Mathf.Clamp(relative.y,-limit.y,limit.y)-relative.y;
                            var correction=wall.transform.TransformVector(shift);
                            if(correction.sqrMagnitude>.05f*.05f)continue;
                            preview.transform.position=preferred+correction;
                            if(wall.FitsWindowOpening(sources[0]))
                            {position=preview.transform.position;fits=true;break;}
                            preview.transform.position=preferred;
                        }
                    }
                    if(!partialWindow&&!fits&&sources.Length>0&&!walls.Any(w=>sources.All(s=>w.SupportsOpening(s,true))))
                    {
                        var tangent=rotation*(entry.wallX?Vector3.forward:Vector3.right);
                        var preferred=position;
                        float span=entry.wallX?size.z:size.x;
                        int steps=Mathf.Clamp(Mathf.CeilToInt(span/.05f),1,160);
                        for(int step=1;step<=steps&&!fits;step++)
                            foreach(int sign in new[]{-1,1})
                            {
                                position=preferred+tangent*(span*step/steps*sign);
                                preview.transform.position=position;
                                if(walls.Any(Fits)){fits=true;break;}
                            }
                    }
                    if(!fits)
                    {if(current!=null)rejected.Add(entry);continue;}
                    float yaw=Mathf.Repeat(block.transform.yaw+entry.relativeYaw,360);
                    if(current==null || (current.transform.position-position).sqrMagnitude>.00000001f || Mathf.Abs(Mathf.DeltaAngle(current.transform.yaw,yaw))>.0001f)
                        restored.Add((entry,position,yaw));
                    else entry.displaced=false;
                }
                finally{if(Application.isPlaying)UnityEngine.Object.Destroy(preview);else UnityEngine.Object.DestroyImmediate(preview);}
            }
        }
    }
}
