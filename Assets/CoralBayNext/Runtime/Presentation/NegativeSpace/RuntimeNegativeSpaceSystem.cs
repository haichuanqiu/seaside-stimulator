using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Owned by one loaded island. Cached contours are runtime state, not save data.
    public sealed class RuntimeNegativeSpaceSystem
    {
        readonly HashSet<RuntimeNegativeSpace> sources=new HashSet<RuntimeNegativeSpace>();
        readonly HashSet<RuntimeCutSurface> surfaces=new HashSet<RuntimeCutSurface>();
        public void Clear()
        {
            foreach(var surface in surfaces)if(surface){surface.cuts.Clear();surface.Restore();if(surface.proxy)Object.Destroy(surface.proxy.gameObject);}
            foreach(var source in sources)if(source){source.target=null;source.initialized=false;}
            sources.Clear();surfaces.Clear();
        }
        public void Synchronize(IEnumerable<GameObject> objects,Transform root)
        {
            var currentSources=new HashSet<RuntimeNegativeSpace>();var currentSurfaces=new HashSet<RuntimeCutSurface>();
            var deckOpenings = new HashSet<RuntimeNegativeSpace>();
            foreach (var obj in objects)
            {
                if (!obj) continue;
                foreach (var source in obj.GetComponentsInChildren<RuntimeNegativeSpace>(true))
                {
                    if (!source.enabled || !source.volume) continue;
                    if (!source.floorOpening) currentSources.Add(source);
                    else if (source.cutSupportingDeck && source.isActiveAndEnabled) deckOpenings.Add(source);
                }
                currentSurfaces.UnionWith(obj.GetComponentsInChildren<RuntimeCutSurface>(true));
            }
            var dirty=new HashSet<RuntimeCutSurface>();
            foreach(var old in sources)if(!currentSources.Contains(old)&&old&&old.target){old.target.cuts.Remove(old);dirty.Add(old.target);old.target=null;old.initialized=false;}
            foreach(var old in surfaces)if(old&&!currentSurfaces.Contains(old)){old.cuts.Clear();old.Restore();if(old.proxy)Object.Destroy(old.proxy.gameObject);}
            var lookup=new Dictionary<Collider,RuntimeCutSurface>();
            foreach(var surface in currentSurfaces){surface.UpdateProxy(root);lookup[surface.proxy]=surface;}
            foreach (var surface in currentSurfaces)
                if (surface.acceptsFloorInsets && SyncDeckOpenings(surface, deckOpenings)) dirty.Add(surface);
            Physics.SyncTransforms();
            foreach(var source in currentSources)
            {
                if(!source.Changed)continue;
                if(source.target){source.target.cuts.Remove(source);dirty.Add(source.target);}source.target=null;
                var box=source.volume;var scale=box.transform.lossyScale;var size=Vector3.Scale(box.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)))*.5f;
                var center=box.transform.TransformPoint(box.center);float best=float.PositiveInfinity;
                var owner=source.GetComponentInParent<NodeView>();
                foreach(var hit in Physics.OverlapBox(center,size,box.transform.rotation,~0,QueryTriggerInteraction.Collide))
                {
                    if(!lookup.TryGetValue(hit,out var target)||target.GetComponentInParent<NodeView>()==owner)continue;
                    var path=target.ProjectSource(source);if(path==null)continue;
                    float distance=(hit.ClosestPoint(center)-center).sqrMagnitude;
                    if(distance>=best)continue;best=distance;source.target=target;
                }
                if(source.target){source.target.cuts[source]=source.target.ProjectSource(source);dirty.Add(source.target);}
                source.Remember();
            }
            foreach(var target in dirty)if(target&&currentSurfaces.Contains(target))target.Rebuild();
            sources.Clear();sources.UnionWith(currentSources);surfaces.Clear();surfaces.UnionWith(currentSurfaces);
        }

        static bool SyncDeckOpenings(RuntimeCutSurface deck, HashSet<RuntimeNegativeSpace> openings)
        {
            bool changed = false;
            var house = deck.GetComponentInParent<HouseView>();
            foreach (var previous in deck.cuts.Keys.ToArray())
                if (!previous || (previous.floorOpening && !openings.Contains(previous)))
                    changed |= deck.cuts.Remove(previous);

            foreach (var opening in openings)
            {
                var contour = house && opening.GetComponentInParent<HouseView>() == house
                    ? deck.ProjectSource(opening) : null;
                if (contour == null)
                    changed |= deck.cuts.Remove(opening);
                else if (!deck.cuts.TryGetValue(opening, out var old) || !old.SequenceEqual(contour))
                {
                    deck.cuts[opening] = contour;
                    changed = true;
                }
            }
            return changed;
        }
    }
}
