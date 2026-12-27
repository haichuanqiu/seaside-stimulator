using UnityEngine;

namespace PearlResort
{
    internal sealed class ShoreGridController
    {
        readonly IslandPlay _owner;
        internal ShoreGridController(IslandPlay _owner) => this._owner = _owner;

        internal bool Contains(Plot p,Vector3 v,float extra=.02f)=>_owner.planting.Contains(p,v,extra);
        // Scenery stays in the scene and comes back when the footprint is cleared.
        internal void RefreshRocks()
        {
            foreach(Transform t in _owner.land.Find("Shore grove") ?? _owner.land)
            {
                if(!t.name.StartsWith("reef-rock-")) continue;
                bool occupied=_owner.data.plots.Exists(p=>p.kind!=Kind.Shell && Contains(p,t.position,1.1f));
                t.gameObject.SetActive(!occupied);
            }
        }
    }
}
