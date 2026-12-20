using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoralBayNext.Presentation
{
    // Authored room volumes use their collider. Procedural decks supply their editable footprint.
    [ExecuteAlways]
    public sealed class WalkDryVolume : MonoBehaviour
    {
        static readonly Dictionary<Scene,List<WalkDryVolume>> byScene = new();
        Scene registeredScene;
        public Collider Shape { get; private set; }
        public DryFootprint Footprint { get; internal set; }

        public bool TryGetWorldBounds(out Bounds bounds)
        {
            if (Footprint != null)
            {
                bounds = TransformBounds(transform.localToWorldMatrix, Footprint.LocalBounds);
                return Footprint.Parts.Count != 0;
            }
            if (Shape && Shape.enabled)
            {
                bounds = Shape.bounds;
                return true;
            }
            bounds = default;
            return false;
        }

        public static Bounds TransformBounds(Matrix4x4 matrix, Bounds local)
        {
            var e = local.extents;
            var extent = new Vector3(
                Mathf.Abs(matrix.m00)*e.x + Mathf.Abs(matrix.m01)*e.y + Mathf.Abs(matrix.m02)*e.z,
                Mathf.Abs(matrix.m10)*e.x + Mathf.Abs(matrix.m11)*e.y + Mathf.Abs(matrix.m12)*e.z,
                Mathf.Abs(matrix.m20)*e.x + Mathf.Abs(matrix.m21)*e.y + Mathf.Abs(matrix.m22)*e.z);
            return new Bounds(matrix.MultiplyPoint3x4(local.center), 2*extent);
        }

        public static IReadOnlyList<WalkDryVolume> InScene(Scene scene) =>
            byScene.TryGetValue(scene,out var list) ? list : Array.Empty<WalkDryVolume>();

        // Walking queries share a frame snapshot. Keep editing and small scenes live.
        // Padding includes the 1.5 m band used by GoodWater's hull swell.
        sealed class Grid
        {
            public int frame = -1;
            bool scanAll;
            readonly Dictionary<Vector2Int,List<WalkDryVolume>> cells = new();
            readonly Stack<List<WalkDryVolume>> pool = new();
            static Vector2Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x / 16f), Mathf.FloorToInt(p.z / 16f));

            public IReadOnlyList<WalkDryVolume> Query(List<WalkDryVolume> volumes, Vector3 point)
            {
                if (frame != Time.frameCount)
                {
                    foreach (var bucket in cells.Values) { bucket.Clear(); pool.Push(bucket); }
                    cells.Clear();
                    scanAll = false;
                    foreach (var v in volumes)
                    {
                        if (!v.TryGetWorldBounds(out var b)) continue;
                        b.Expand(3.2f);
                        var lo = Cell(b.min);
                        var hi = Cell(b.max);
                        // Avoid indexing enormous user-drawn footprints into thousands of cells.
                        if (b.size.x > 512f || b.size.z > 512f) { scanAll = true; break; }
                        for (int x = lo.x; x <= hi.x; x++)
                        for (int z = lo.y; z <= hi.y; z++)
                        {
                            var key = new Vector2Int(x,z);
                            if (!cells.TryGetValue(key,out var bucket))
                                cells.Add(key,bucket = pool.Count > 0 ? pool.Pop() : new List<WalkDryVolume>());
                            bucket.Add(v);
                        }
                    }
                    frame = Time.frameCount;
                }
                if (scanAll) return volumes;
                return cells.TryGetValue(Cell(point),out var local) ? local : Array.Empty<WalkDryVolume>();
            }
        }
        static readonly Dictionary<Scene, Grid> grids = new();
        public static IReadOnlyList<WalkDryVolume> NearWaterline(Scene scene, Vector3 point)
        {
            if (!byScene.TryGetValue(scene,out var list)) return Array.Empty<WalkDryVolume>();
            if (list.Count < 32 || !Application.isPlaying || !IslandWalkPlayer.Active) return list;
            if (!grids.TryGetValue(scene,out var grid)) grids.Add(scene,grid = new Grid());
            return grid.Query(list,point);
        }

        void OnEnable()
        {
            registeredScene = gameObject.scene;
            if (!registeredScene.IsValid()) return;
            Shape = GetComponent<Collider>();
            if (!byScene.TryGetValue(registeredScene,out var list))
                byScene.Add(registeredScene,list=new List<WalkDryVolume>());
            if (grids.TryGetValue(registeredScene,out var grid)) grid.frame = -1;
            if (!list.Contains(this)) list.Add(this);
        }

        void OnDisable()
        {
            if (!byScene.TryGetValue(registeredScene,out var list)) return;
            list.Remove(this);
            if (grids.TryGetValue(registeredScene,out var grid)) grid.frame = -1;
            if (list.Count == 0) { byScene.Remove(registeredScene); grids.Remove(registeredScene); }
        }

        public static bool Contains(Scene scene,Vector3 point)
        {
            var list = NearWaterline(scene,point);
            for (int i = 0; i < list.Count; i++)
            {
                var volume = list[i];
                if (volume.Footprint != null)
                {
                    if (volume.Footprint.Contains(volume.transform.InverseTransformPoint(point))) return true;
                }
                else if (volume.Shape && volume.Shape.enabled && volume.Shape.bounds.Contains(point) &&
                    (volume.Shape.ClosestPoint(point)-point).sqrMagnitude < .000001f) return true;
            }
            return false;
        }
    }
}
