using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    internal sealed class BuildLandingController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildLandingController(IslandBuildingEditor _owner) => this._owner = _owner;

        // Session changes can also be loads, terrain recuts, deletions and undo.
        internal void QueueNewRooms()
        {
            if (!_owner.editing || !_owner.Session.IsUserCommit || _owner.landingStrength <= 0) return;
            var before = _owner.Session.PreviousDocument;
            if (before == null && _owner.Session.ChangedAssembly == null) return;
            var doc = _owner.Session.Document;
            foreach (var node in _owner.Session.ChangedAssembly ?? doc.nodes)
            {
                if (node is not (HouseNode or HouseBlockNode) || doc.Find(node.id)==null ||
                    before?.Find(node.id)!=null) continue;
                if (node is HouseBlockNode && (before==null
                    ? _owner.Session.ChangedAssembly.Any(n=>n.id==node.parentId)
                    : before.Find(node.parentId)==null)) continue;
                _owner.queuedLandings.Add(node.id);
            }
        }

        void BeginLanding(string id)
        {
            if (!_owner.TryGetNodeObject(id,out var root)) return;
            var node = _owner.Session.Document.Find(id);
            bool house = node is HouseNode or HouseBlockNode;
            var shot = new IslandBuildingEditor.Landing { id=id, house=house, duration=house ? .41f:.225f };
            Bounds bounds=default;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.forceRenderingOff || !r.TryGetComponent<MeshFilter>(out var filter)
                    || !filter.sharedMesh || r.GetComponentInParent<Canvas>() || r.isPartOfStaticBatch) continue;
                var mats=r.sharedMaterials;
                if (mats.Length==0) continue;
                if (shot.parts.Count==0) bounds=r.bounds;
                else bounds.Encapsulate(r.bounds);
                var part=new IslandBuildingEditor.Piece {source=r, filter=filter, materials=mats};
                if (r.HasPropertyBlock()) { part.props=new MaterialPropertyBlock(); r.GetPropertyBlock(part.props); }
                shot.parts.Add(part);
            }
            if (shot.parts.Count==0) return;
            shot.foot=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            foreach (var part in shot.parts)
            {
                var r=part.source;
                float height=Mathf.InverseLerp(bounds.min.y,bounds.max.y,r.bounds.center.y);
                var tag=r.GetComponentInParent<HouseVisualPart>();
                if (house && tag)
                    height=tag.kind switch {
                        HouseVisualPartKind.Roof => 1f,
                        HouseVisualPartKind.Floor or HouseVisualPartKind.Support => 0f,
                        HouseVisualPartKind.Wall => .43f,
                        _ => height };
                part.delay=house ? .115f*height : 0;
                part.lift=house ? Mathf.Clamp(bounds.size.y*.105f,.22f,.84f)*(.25f+.75f*height)
                                : Mathf.Clamp(bounds.size.y*.14f,.055f,.25f);
            }
            _owner.landings.Add(shot);
        }

        // Only the submitted render matrices move. Physics, snapping, document poses
        // and the geometry used by the room solver stay at their committed positions.
        internal void TickLandings()
        {
            if (!_owner.editing || _owner.landingStrength<=0) { ClearLandings(); return; }
            foreach (var id in _owner.queuedLandings)
                if (!string.IsNullOrEmpty(id)) BeginLanding(id);
            _owner.queuedLandings.Clear();
            for(int i=_owner.landings.Count-1;i>=0;i--)
            {
                var shot=_owner.landings[i];
                // Building a mesh can take most of a frame. Never skip the contact beat.
                float age=shot.age;
                shot.age+=Mathf.Min(Time.unscaledDeltaTime,1f/30f);
                if (age>=shot.duration || !_owner.TryGetNodeObject(shot.id,out _) || _owner.dragging && _owner.dragId==shot.id)
                {
                    IslandBuildingEditor.Restore(shot);
                    _owner.landings.RemoveAt(i);
                    continue;
                }
                foreach (var part in shot.parts)
                {
                    var r=part.source;
                    if(!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if(!part.filter || !part.filter.sharedMesh) { r.forceRenderingOff=false; continue; }
                    float t=Mathf.Clamp01((age-part.delay)/(shot.duration-part.delay));
                    // Ease into contact, one small rebound, then an exact rest.
                    float fall=Mathf.Clamp01(t/.56f);
                    float settle=Mathf.Clamp01((t-.56f)/.44f);
                    float lift=1-fall*fall + .195f*Mathf.Sin(settle*Mathf.PI)*(1-settle);
                    float compression=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.4f)/.34f));
                    float scaleY=1-_owner.landingStrength*((shot.house ? .025f:.09f)*(1-fall)
                        +(shot.house ? .021f:.042f)*compression);
                    float side=1+(shot.house?0:.023f)*compression*_owner.landingStrength;
                    var offset=Vector3.up*(part.lift*lift*_owner.landingStrength);
                    var pose=Matrix4x4.TRS(shot.foot+offset,Quaternion.identity,new Vector3(side,scaleY,side))
                        *Matrix4x4.Translate(-shot.foot)*r.localToWorldMatrix;
                    var mesh=part.filter.sharedMesh;
                    if(mesh.subMeshCount==0) continue;
                    r.forceRenderingOff=true;
                    for(int j=0;j<part.materials.Length;j++)
                    {
                        var mat=part.materials[j];
                        if (!mat) continue;
                        var rp=new RenderParams(mat) {layer=r.gameObject.layer,renderingLayerMask=r.renderingLayerMask,
                            shadowCastingMode=r.shadowCastingMode,receiveShadows=r.receiveShadows,matProps=part.props};
                        Graphics.RenderMesh(rp,mesh,Mathf.Min(j,mesh.subMeshCount-1),pose);
                    }
                }
            }
        }
        internal void ClearLandings()
        {
            foreach(var shot in _owner.landings) IslandBuildingEditor.Restore(shot);
            _owner.landings.Clear();
            _owner.queuedLandings.Clear();
        }
    }
}
