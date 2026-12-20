using System.Collections.Generic;
using CoralBayNext.Presentation;
using UnityEngine;


namespace GoodWater
{
    // One texture row per convex air volume. World bounds precede its outward-facing planes.
    internal sealed class GoodWaterCutouts
    {
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh,List<Vector4>> meshPlanes = new();
        struct Row
        {
            public Matrix4x4 matrix;
            public Bounds localBounds;
            public IReadOnlyList<Vector4> planes;
            public float bottom;
        }
        readonly List<Row> rows = new();
        readonly List<int> order = new();
        Color[] pixels;
        Texture2D texture;

        static readonly int Count = Shader.PropertyToID("_GWCutCount");
        static readonly int Shapes = Shader.PropertyToID("_GWCutShapes");

        List<Vector4> Planes(Mesh mesh)
        {
            if (meshPlanes.TryGetValue(mesh, out var planes)) return planes;
            planes = new List<Vector4>();
            var points = mesh.vertices;
            var interior = Vector3.zero;
            foreach (var point in points) interior += point;
            interior /= Mathf.Max(1, points.Length);
            var faces = mesh.triangles;
            for (int i=0; i<faces.Length; i+=3)
            {
                var a=points[faces[i]];
                var n=Vector3.Cross(points[faces[i+1]]-a, points[faces[i+2]]-a).normalized;
                if (n.sqrMagnitude < .5f) continue;
                if (Vector3.Dot(n,interior-a)>0) n=-n;
                var plane=new Vector4(n.x,n.y,n.z,-Vector3.Dot(n,a));
                bool duplicate=false;
                foreach (var existing in planes)
                    if ((existing-plane).sqrMagnitude < .0000001f) { duplicate=true; break; }
                if (!duplicate) planes.Add(plane);
            }
            meshPlanes.Add(mesh,planes);
            return planes;
        }

        bool ReadPart(WalkDryVolume volume, int index, out Bounds bounds, out IReadOnlyList<Vector4> planes)
        {
            planes = null;
            if (volume.Footprint != null)
            {
                var part = volume.Footprint.Parts[index];
                bounds = part.bounds;
                planes = part.sidePlanes;
                return true;
            }
            var shape = volume.Shape;
            if (shape && shape.enabled)
            {
                if (shape is BoxCollider box)
                {
                    bounds = new Bounds(box.center, box.size);
                    return true;
                }
                if (shape is MeshCollider hull && hull.convex && hull.sharedMesh && hull.sharedMesh.isReadable)
                {
                    bounds = hull.sharedMesh.bounds;
                    planes = Planes(hull.sharedMesh);
                    return true;
                }
            }
            bounds = default;
            return false;
        }

        // Match the horizontal half-plane distances used by StructureSwell on the GPU.
        internal float WaterlineDistance(IReadOnlyList<WalkDryVolume> volumes, Vector3 point, float nearest)
        {
            for (int v = 0; v < volumes.Count; v++)
            {
                var volume = volumes[v];
                if (!volume.TryGetWorldBounds(out var world)) continue;
                var min = world.min;
                var max = world.max;
                if (point.y < min.y || point.y > max.y || point.x < min.x-nearest || point.x > max.x+nearest ||
                    point.z < min.z-nearest || point.z > max.z+nearest) continue;
                var inverse = volume.transform.worldToLocalMatrix;
                var local = inverse.MultiplyPoint3x4(point);
                var normals = inverse.transpose;
                int parts = volume.Footprint?.Parts.Count ?? 1;
                for (int i = 0; i < parts; i++)
                {
                    if (!ReadPart(volume, i, out var bounds, out var planes)) continue;
                    float gap = 0;
                    void Measure(Vector3 normal, float d)
                    {
                        if (d <= 0) return;
                        var n = normals.MultiplyVector(normal);
                        gap = Mathf.Max(gap, d/Mathf.Sqrt(Mathf.Max(1e-12f, n.x*n.x+n.z*n.z)));
                    }
                    for (int axis = 0; axis < 3; axis++)
                    {
                        var normal = Vector3.zero;
                        normal[axis] = 1;
                        Measure(normal, Mathf.Abs(local[axis]-bounds.center[axis])-bounds.extents[axis]);
                    }
                    if (planes != null)
                        for (int k = 0; k < planes.Count && gap < nearest; k++)
                        {
                            var plane = planes[k];
                            Measure(plane, Vector3.Dot((Vector3)plane, local)+plane.w);
                        }
                    nearest = Mathf.Min(gap, nearest);
                    if (nearest == 0) return 0;
                }
            }
            return nearest;
        }

        internal void Bind(IReadOnlyList<WalkDryVolume> volumes, MaterialPropertyBlock block)
        {
            int count=0, width=0;
            bool changed=false;
            for (int i = 0; i < volumes.Count; i++)
            {
                var volume = volumes[i];
                if (!volume) continue;
                var matrix = volume.transform.localToWorldMatrix;
                int parts = volume.Footprint?.Parts.Count ?? 1;
                for (int part = 0; part < parts; part++)
                {
                    if (!ReadPart(volume, part, out var bounds, out var planes)) continue;
                    if (count == rows.Count) rows.Add(default);
                    var row = rows[count];
                    if (!row.matrix.Equals(matrix) || !ReferenceEquals(row.planes, planes) || !row.localBounds.Equals(bounds))
                    {
                        changed=true;
                        rows[count] = new Row { matrix=matrix, planes=planes, localBounds=bounds,
                            bottom=WalkDryVolume.TransformBounds(matrix,bounds).min.y };
                    }
                    width = Mathf.Max(width, 8 + (planes?.Count ?? 0));
                    count++;
                }
            }
            if (count<rows.Count) { rows.RemoveRange(count,rows.Count-count); changed=true; }
            block.SetInt(Count,count);
            if (count==0) return;

            bool resized=!texture || texture.width<width || texture.height<count;
            if (resized)
            {
                ReleaseTexture();
                texture=new Texture2D(Mathf.NextPowerOfTwo(width),Mathf.NextPowerOfTwo(count),TextureFormat.RGBAFloat,false,true)
                { name="Water cutout planes", hideFlags=HideFlags.HideAndDontSave, filterMode=FilterMode.Point };
                pixels=new Color[texture.width*texture.height];
            }
            // Keep source slots stable for change detection. Shader loops stop at
            // the first volume above the query, skipping entire upper floors.
            if (resized || changed)
            {
                order.Clear();
                for (int i=0;i<count;i++) order.Add(i);
                order.Sort(CompareHeight);
                for (int i=0;i<count;i++) WriteRow(rows[order[i]],i*texture.width);
                texture.SetPixels(pixels);
                texture.Apply(false,false);
            }
            block.SetTexture(Shapes,texture);
        }

        int CompareHeight(int a,int b)
        {
            int comparison=rows[a].bottom.CompareTo(rows[b].bottom);
            return comparison!=0 ? comparison : a.CompareTo(b);
        }

        void WriteRow(Row row,int dst)
        {
            // Derive bounds from the current render transform, including between physics steps.
            var matrix=row.matrix;
            var local=row.localBounds;
            var world=WalkDryVolume.TransformBounds(matrix,local);
            var lo=world.min;
            var hi=world.max;
            pixels[dst++]=new Color(lo.x,lo.y,lo.z,6+(row.planes?.Count??0));
            pixels[dst++]=new Color(hi.x,hi.y,hi.z,0);
            var transformPlane=matrix.inverse.transpose;
            void Add(Vector4 p)=>pixels[dst++]=(Color)(transformPlane*p);
            var min=local.min;
            var max=local.max;
            Add(new Vector4(-1,0,0,min.x)); Add(new Vector4(1,0,0,-max.x));
            Add(new Vector4(0,-1,0,min.y)); Add(new Vector4(0,1,0,-max.y));
            Add(new Vector4(0,0,-1,min.z)); Add(new Vector4(0,0,1,-max.z));
            if (row.planes!=null) for (int i=0; i<row.planes.Count; i++) Add(row.planes[i]);
        }

        void ReleaseTexture()
        {
            if (!texture) return;
            if (Application.isPlaying) Object.Destroy(texture); else Object.DestroyImmediate(texture);
            texture=null;
        }

        internal void Release() { ReleaseTexture(); meshPlanes.Clear(); pixels=null; rows.Clear(); }
    }
}
