using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        [Header("Placement feedback")]
        [SerializeField, Range(0, 1.5f)] float landingStrength = 1f;
        readonly List<Landing> landings = new();
        readonly HashSet<string> queuedLandings = new();

        sealed class Landing
        {
            public string id;
            public float age, duration;
            public Vector3 foot;
            public bool house;
            public readonly List<Piece> parts = new();
        }

        sealed class Piece
        {
            public MeshRenderer source;
            public MeshFilter filter;
            public Material[] materials;
            public MaterialPropertyBlock props;
            public float delay, lift;
        }

        // Session changes can also be loads, terrain recuts, deletions and undo.
        void QueueNewRooms()
        {
            if (!editing || !Session.IsUserCommit || landingStrength <= 0) return;
            var before = Session.PreviousDocument;
            if (before == null && Session.ChangedAssembly == null) return;
            var doc = Session.Document;
            foreach (var node in Session.ChangedAssembly ?? doc.nodes)
            {
                if (node is not (HouseNode or HouseBlockNode) || doc.Find(node.id)==null ||
                    before?.Find(node.id)!=null) continue;
                if (node is HouseBlockNode && (before==null
                    ? Session.ChangedAssembly.Any(n=>n.id==node.parentId)
                    : before.Find(node.parentId)==null)) continue;
                queuedLandings.Add(node.id);
            }
        }

        void BeginLanding(string id)
        {
            if (!TryGetNodeObject(id,out var root)) return;
            var node = Session.Document.Find(id);
            bool house = node is HouseNode or HouseBlockNode;
            var shot = new Landing { id=id, house=house, duration=house ? .41f:.225f };
            Bounds bounds=default;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.forceRenderingOff || !r.TryGetComponent<MeshFilter>(out var filter)
                    || !filter.sharedMesh || r.GetComponentInParent<Canvas>() || r.isPartOfStaticBatch) continue;
                var mats=r.sharedMaterials;
                if (mats.Length==0) continue;
                if (shot.parts.Count==0) bounds=r.bounds;
                else bounds.Encapsulate(r.bounds);
                var part=new Piece {source=r, filter=filter, materials=mats};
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
            landings.Add(shot);
        }

        // Only the submitted render matrices move. Physics, snapping, document poses
        // and the geometry used by the room solver stay at their committed positions.
        void TickLandings()
        {
            if (!editing || landingStrength<=0) { ClearLandings(); return; }
            foreach (var id in queuedLandings)
                if (!string.IsNullOrEmpty(id)) BeginLanding(id);
            queuedLandings.Clear();
            for(int i=landings.Count-1;i>=0;i--)
            {
                var shot=landings[i];
                // Building a mesh can take most of a frame. Never skip the contact beat.
                float age=shot.age;
                shot.age+=Mathf.Min(Time.unscaledDeltaTime,1f/30f);
                if (age>=shot.duration || !TryGetNodeObject(shot.id,out _) || dragging && dragId==shot.id)
                {
                    Restore(shot);
                    landings.RemoveAt(i);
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
                    float scaleY=1-landingStrength*((shot.house ? .025f:.09f)*(1-fall)
                        +(shot.house ? .021f:.042f)*compression);
                    float side=1+(shot.house?0:.023f)*compression*landingStrength;
                    var offset=Vector3.up*(part.lift*lift*landingStrength);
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

        static void Restore(Landing shot)
        {
            foreach(var part in shot.parts) if(part.source) part.source.forceRenderingOff=false;
        }
        void ClearLandings()
        {
            foreach(var shot in landings) Restore(shot);
            landings.Clear();
            queuedLandings.Clear();
        }

    }
}
