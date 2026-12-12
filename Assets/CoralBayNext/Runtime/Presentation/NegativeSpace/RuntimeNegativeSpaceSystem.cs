using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Owned by one loaded island. Cached contours are runtime state, not save data.
    public sealed class RuntimeNegativeSpaceSystem
    {
        readonly Dictionary<int, CutScope> scopes = new();

        sealed class Members
        {
            public readonly HashSet<RuntimeNegativeSpace> sources = new();
            public readonly HashSet<RuntimeCutSurface> surfaces = new();
            public readonly HashSet<RuntimeNegativeSpace> decks = new();
        }

        public void Clear()
        {
            foreach (var scope in scopes.Values) scope.Clear();
            scopes.Clear();
        }

        static int Scope(Component component)
        {
            var house = component.GetComponentInParent<HouseView>(true);
            return house ? house.GetInstanceID() : 0;
        }

        public void Synchronize(IEnumerable<GameObject> objects,Transform root) => Collect(objects,root,false,null);
        public void RegisterPlaced(IEnumerable<GameObject> objects,Transform root) => Collect(objects,root,true,null);
        public void SynchronizeHouse(HouseView house,Transform root)
        {
            if (house) Collect(new[] { house.gameObject },root,false,Scope(house));
        }

        void Collect(IEnumerable<GameObject> objects,Transform root,bool append,int? only)
        {
            var groups = new Dictionary<int,Members>();
            Members Group(int id)
            {
                if (!groups.TryGetValue(id,out var group)) groups.Add(id,group=new Members());
                return group;
            }
            foreach (var obj in objects)
            {
                if (!obj) continue;
                foreach (var source in obj.GetComponentsInChildren<RuntimeNegativeSpace>(true))
                {
                    if (!source.enabled || !source.volume) continue;
                    var id=Scope(source);
                    if (only.HasValue && id!=only.Value) continue;
                    if (!source.floorOpening)
                    {
                        Group(id).sources.Add(source);
                        if(source.isActiveAndEnabled && source.GetComponent<CurvedPool>())Group(id).decks.Add(source);
                    }
                    else if (source.isActiveAndEnabled)
                    {
                        // Stairs notify their house as a group. Standalone floor inserts
                        // must invalidate the room slab as well as the supporting deck.
                        if (!source.GetComponentInParent<BezierStairView>(true)) source.Remember();
                        if (source.cutSupportingDeck) Group(id).decks.Add(source);
                    }
                }
                foreach (var surface in obj.GetComponentsInChildren<RuntimeCutSurface>(true))
                {
                    int id=Scope(surface);
                    if (!only.HasValue || only.Value==id) Group(id).surfaces.Add(surface);
                }
            }
            if (!append)
                foreach (int id in scopes.Keys.Where(id=>(!only.HasValue || only.Value==id) && !groups.ContainsKey(id)).ToArray())
                {
                    scopes[id].Clear();
                    scopes.Remove(id);
                }
            // Release old ownership before binding anything at its new address.
            if (!append)
                foreach (var pair in groups)
                    if (scopes.TryGetValue(pair.Key,out var previous)) previous.ReleaseRemoved(pair.Value);
            if (groups.Count==0) return;
            foreach (var pair in groups)
            {
                if (!scopes.TryGetValue(pair.Key,out var scope)) scopes.Add(pair.Key,scope=new CutScope());
                scope.Update(pair.Value,root,append);
            }
        }

        sealed class CutScope
        {
            readonly HashSet<RuntimeNegativeSpace> sources=new HashSet<RuntimeNegativeSpace>();
            readonly HashSet<RuntimeCutSurface> surfaces=new HashSet<RuntimeCutSurface>();
            readonly HashSet<RuntimeNegativeSpace> knownDeckOpenings = new();
            public void Clear()
            {
                foreach(var surface in surfaces)if(surface){surface.cuts.Clear();surface.Restore();if(surface.proxy)Object.Destroy(surface.proxy.gameObject);surface.proxy=null;}
                foreach(var source in sources)if(source && (!source.target || surfaces.Contains(source.target))){source.target=null;source.initialized=false;}
                sources.Clear();surfaces.Clear();knownDeckOpenings.Clear();
            }
            public void ReleaseRemoved(Members members)
            {
                var dirty = new HashSet<RuntimeCutSurface>();
                foreach (var old in sources)
                {
                    if (!old || members.sources.Contains(old) || !old.target || !surfaces.Contains(old.target)) continue;
                    old.target.cuts.Remove(old);
                    dirty.Add(old.target);
                    old.target=null;
                    old.initialized=false;
                }
                foreach (var old in surfaces)
                {
                    if (!old || members.surfaces.Contains(old)) continue;
                    old.cuts.Clear();
                    old.Restore();
                    if (old.proxy) Object.Destroy(old.proxy.gameObject);
                    old.proxy=null;
                }
                foreach (var surface in dirty)
                    if (members.surfaces.Contains(surface)) surface.Rebuild();
            }
            public void Update(Members members,Transform root,bool append)
            {
                var currentSources=members.sources;
                var currentSurfaces=members.surfaces;
                var deckOpenings=members.decks;
                if (append && currentSources.Count == 0 && currentSurfaces.Count == 0 && deckOpenings.Count == 0) return;
                var dirty=new HashSet<RuntimeCutSurface>();
                if (!append) knownDeckOpenings.Clear();
                knownDeckOpenings.UnionWith(deckOpenings);
                var lookup=new Dictionary<Collider,RuntimeCutSurface>();
                if (append)
                    foreach (var surface in surfaces)
                        if (surface && surface.proxy) lookup[surface.proxy] = surface;
                foreach(var surface in currentSurfaces){surface.UpdateProxy(root);lookup[surface.proxy]=surface;}
                foreach (var surface in currentSurfaces)
                    if (surface.acceptsFloorInsets && SyncDeckOpenings(surface, knownDeckOpenings)) dirty.Add(surface);
                if (append && deckOpenings.Count > 0)
                    foreach (var deck in surfaces)
                        if (deck && deck.acceptsFloorInsets && !currentSurfaces.Contains(deck) &&
                            SyncDeckOpenings(deck, knownDeckOpenings)) dirty.Add(deck);
                Physics.SyncTransforms();
                foreach(var source in currentSources)
                {
                    if(!source.Changed && sources.Contains(source) && source.target &&
                        (currentSurfaces.Contains(source.target) || (append && surfaces.Contains(source.target))))continue;
                    var previousTarget=source.target;
                    bool windowSource=RuntimeCutSurface.IsWindow(source);
                    bool bestSupported=false;
                    if(source.target){source.target.cuts.Remove(source);dirty.Add(source.target);}source.target=null;
                    var box=source.volume;var scale=box.transform.lossyScale;var size=Vector3.Scale(box.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)))*.5f;
                    var center=box.transform.TransformPoint(box.center);float best=float.PositiveInfinity;
                    var owner=source.GetComponentInParent<NodeView>();
                    foreach(var hit in Physics.OverlapBox(center,size,box.transform.rotation,~0,QueryTriggerInteraction.Collide))
                    {
                        if(!lookup.TryGetValue(hit,out var target)||target.GetComponentInParent<NodeView>()==owner)continue;
                        if(target.acceptsFloorInsets && source.GetComponent<CurvedPool>())continue;
                        var path=target.ProjectSource(source);if(path==null)continue;
                        float distance=(hit.ClosestPoint(center)-center).sqrMagnitude;
                        bool supported=windowSource && target.FitsWindowOpening(source);
                        if(bestSupported && !supported)continue;
                        if(supported==bestSupported && (distance>best || distance==best && target!=previousTarget))continue;
                        bestSupported=supported;best=distance;source.target=target;
                    }
                    if(source.target){source.target.cuts[source]=source.target.ProjectSource(source);dirty.Add(source.target);}
                    source.Remember();
                }
                foreach(var target in dirty)if(target&&(currentSurfaces.Contains(target)||(append && surfaces.Contains(target))))target.Rebuild();
                if (!append) { sources.Clear(); surfaces.Clear(); }
                sources.UnionWith(currentSources); surfaces.UnionWith(currentSurfaces);
            }
        }

        static bool SyncDeckOpenings(RuntimeCutSurface deck, HashSet<RuntimeNegativeSpace> openings)
        {
            bool changed = false;
            foreach (var previous in deck.cuts.Keys.ToArray())
                if (!previous || ((previous.floorOpening || previous.GetComponent<CurvedPool>()) && !openings.Contains(previous)))
                    changed |= deck.cuts.Remove(previous);

            foreach (var opening in openings)
            {
                // Collect already groups decks and openings by house, including free-standing island decks.
                if (!opening) continue;
                var contour = opening.isActiveAndEnabled ? deck.ProjectSource(opening) : null;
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
