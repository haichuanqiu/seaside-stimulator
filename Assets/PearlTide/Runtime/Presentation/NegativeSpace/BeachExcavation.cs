using System.Collections.Generic;
using PearlClipperLib;
using UnityEngine;

namespace PearlTide.Presentation
{
    // The island owns the sand, just as its sea owns the waterline cutouts.
    // No building IDs or edits to the authored terrain are needed.
    [DefaultExecutionOrder(350)]
    internal sealed class BeachExcavation : MonoBehaviour
    {
        sealed class Volume
        {
            public readonly Component source;
            public Matrix4x4 pose;
            public DryFootprint footprint;
            public float bottom,lip;
            Path64 contour;

            public Volume(Component source) => this.source=source;

            public bool Refresh()
            {
                var pool=source as CurvedPool;
                var deck=source as RuntimeCutSurface;
                var path=pool ? pool.SandOutline : deck.SandOutline;
                var matrix=source.transform.localToWorldMatrix;
                if (footprint!=null && contour==path && pose==matrix)return false;
                if (footprint==null || contour!=path)
                {
                    if(pool && path==null)return false;
                    contour=path;
                    footprint=pool
                        ? new DryFootprint(path.ConvertAll(q=>new Vector2(q.X/100000f,q.Y/100000f)))
                        : deck.SandFootprint();
                }
                pose=matrix;
                bottom=matrix.MultiplyPoint3x4(Vector3.up*(pool ? pool.SandBase : deck.OriginalBounds.min.y)).y-.015f;
                lip=matrix.MultiplyPoint3x4(Vector3.up*(pool ? pool.SandLip : deck.OriginalBounds.max.y)).y;
                lip=Mathf.Max(bottom+.01f,lip-(pool ? .09f : .045f));
                return true;
            }
        }

        readonly List<Volume> volumes=new();
        readonly List<BeachSandMesh> beaches=new();
        bool dirty;
        float nextPreview, settle;
        bool pendingPhysics;

        internal void Bind(GameObject environment)
        {
            foreach(var surface in environment.GetComponentsInChildren<MeshCollider>(true))
            {
                var mesh=surface.sharedMesh;
                if(!mesh || !mesh.isReadable || mesh.subMeshCount!=1 || surface.isTrigger ||
                   !surface.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh!=mesh ||
                   !surface.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.sharedMaterial ||
                   renderer.sharedMaterial.FindPass("SandElevation")<0)continue;
                beaches.Add(new BeachSandMesh(surface,filter));
            }
        }

        internal void Register(Component source)
        {
            volumes.Add(new Volume(source));
            dirty=true;
        }
        internal void Remove(Component source)
        {
            for(int i=volumes.Count-1;i>=0;i--)
                if(volumes[i].source==source)volumes.RemoveAt(i);
            dirty=true;
        }

        void LateUpdate()
        {
            if(beaches.Count==0)return;
            for(int i=volumes.Count-1;i>=0;i--)
            {
                var v=volumes[i];
                if(!v.source){volumes.RemoveAt(i);dirty=true;}
                else dirty|=v.Refresh();
            }
            // A live drag uses the visual mesh only. Never recook the whole shore per pointer event.
            float now=Time.unscaledTime;
            if(dirty)
            {
                if(now<nextPreview)return;
                nextPreview=now+.06f;
                volumes.Sort((a,b)=>b.bottom.CompareTo(a.bottom));
                foreach(var beach in beaches)
                {
                    beach.Begin();
                    foreach(var v in volumes)
                        if(v.footprint!=null)beach.Include(v.pose,v.footprint,v.bottom,v.lip);
                    beach.Preview();
                }
                dirty=false;
                pendingPhysics=true;
                settle=now+.12f;
            }
            if(pendingPhysics && now>=settle)
            {
                foreach(var beach in beaches)beach.Commit();
                pendingPhysics=false;
            }
        }

        void OnDestroy()
        {
            foreach(var beach in beaches)beach.Dispose();
        }
    }
}
