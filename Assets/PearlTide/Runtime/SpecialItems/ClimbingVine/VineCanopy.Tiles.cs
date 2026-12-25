using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    internal sealed partial class VineGeometry
    {
        // A cut can renumber the entire sample list. Compare the actual inputs
        // to a spray instead of array indices or transient animation slots.
        internal struct Spray
        {
            public Vector3 a,b,n,bow;
            public int steps,slot;
            public uint random;
            public float capacity,reach,bloom;
            public Facet[] facets;

            public Vector3 Center(int j,out float u,out float r)
            {
                u=(j+.58f)/steps;
                var offset=bow*(1-Mathf.Abs(2*u-1));
                r=offset==Vector3.zero?reach:Mathf.Min(reach,capacity-offset.magnitude);
                return Vector3.Lerp(a,b,u)+offset+n*r;
            }

            public bool SameShape(in Spray other)=>
                a.Equals(other.a) && b.Equals(other.b) && n.Equals(other.n) && bow.Equals(other.bow)
                && steps==other.steps && random==other.random && capacity==other.capacity
                && reach==other.reach && bloom==other.bloom;
        }

        readonly Dictionary<Vector3Int,List<Spray>> groups=new();
        readonly Stack<List<Spray>> lists=new();
        readonly List<VineGeometry> buffers=new();
        internal readonly Dictionary<Vector3Int,VineGeometry> changed=new();
        internal Dictionary<Vector3Int,Spray[]> result;

        void BeginTiles()
        {
            foreach(var group in groups.Values){group.Clear();lists.Push(group);}
            groups.Clear();
            changed.Clear();
            result=new();
        }

        void QueueSpray(Spray spray)
        {
            // Pot-local grid. Moving a plant doesn't change the batching.
            var key=Vector3Int.RoundToInt((spray.a+spray.b)*(.5f/1.25f));
            if(!groups.TryGetValue(key,out var group))
                groups.Add(key,group=lists.Count>0?lists.Pop():new List<Spray>());
            group.Add(spray);
        }

        static bool Matches(List<Spray> group,Spray[] prior)
        {
            if(group.Count!=prior.Length)return false;
            for(int i=0;i<prior.Length;i++)
                if(!group[i].SameShape(prior[i]))return false;
            return true;
        }

        void BuildTiles(Dictionary<Vector3Int,Spray[]> previous,CancellationToken token)
        {
            foreach(var entry in groups)
            {
                var key=entry.Key;
                var group=entry.Value;
                if(previous!=null && previous.TryGetValue(key,out var prior) && Matches(group,prior))
                {
                    result.Add(key,prior);
                    AppendFacets(group,prior);
                    continue;
                }

                int index=changed.Count;
                if(index==buffers.Count)buffers.Add(new VineGeometry());
                var tile=buffers[index];
                tile.ResetBuffers();
                var cached=group.ToArray();
                for(int i=0;i<cached.Length;i++)
                {
                    token.ThrowIfCancellationRequested();
                    tile.facets.Clear();
                    tile.GenerateSpray(cached[i]);
                    cached[i].facets=tile.facets.ToArray();
                }
                AppendFacets(group,cached);
                tile.PackLevels();
                tile.bounds.Expand(.04f);
                changed.Add(key,tile);
                result.Add(key,cached);
            }
        }
        internal bool Empty=>vertexCount==0;
    }

    internal sealed partial class VineCanopy
    {
        readonly MeshRenderer stem;
        readonly SubMeshDescriptor[] stemLevels=new SubMeshDescriptor[3];
        readonly Dictionary<Vector3Int,VineTile> tiles=new();
        Dictionary<Vector3Int,VineGeometry.Spray[]> layout;
        internal VineCanopy(MeshRenderer stem)=>this.stem=stem;

        void BindTiles(VineGeometry geometry,VineStroke stroke)
        {
            foreach(var pair in tiles)
                if(!geometry.result.ContainsKey(pair.Key))pair.Value.Dispose();
            if(layout!=null)
                foreach(var key in layout.Keys)
                    if(!geometry.result.ContainsKey(key))tiles.Remove(key);

            foreach(var pair in geometry.changed)
            {
                if(pair.Value.Empty)
                {
                    if(tiles.Remove(pair.Key,out var empty))empty.Dispose();
                    continue;
                }
                if(!tiles.TryGetValue(pair.Key,out var tile))
                    tiles.Add(pair.Key,tile=new VineTile(stem));
                tile.Upload(pair.Value);
                stroke?.Include(tile.renderer);
            }
            layout=geometry.result;
        }

        internal void Dispose()
        {
            foreach(var tile in tiles.Values)tile.Dispose();
            tiles.Clear();
            layout=null;
        }
    }

    internal sealed partial class VineTile
    {
        internal readonly MeshRenderer renderer;
        readonly Mesh mesh;
        internal VineTile(MeshRenderer source)
        {
            var go=new GameObject("Bougainvillea foliage"){layer=source.gameObject.layer};
            go.transform.SetParent(source.transform,false);
            mesh=new Mesh{name="Bougainvillea foliage"};
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=source.sharedMaterial;
            renderer.shadowCastingMode=source.shadowCastingMode;
            renderer.receiveShadows=source.receiveShadows;
            renderer.renderingLayerMask=source.renderingLayerMask;
        }

        internal void Upload(VineGeometry geometry)
        {
            geometry.Upload(mesh,levels);
            flowers=geometry.Flowers;
            hasPetals=geometry.HasPetals;
            activeLevel=-1;
            SelectLevel(mesh,0);
        }

        internal void Dispose()
        {
            if(renderer)
            {
                renderer.enabled=false;
                Object.Destroy(renderer.gameObject);
            }
            if(mesh)Object.Destroy(mesh);
        }
    }
}
