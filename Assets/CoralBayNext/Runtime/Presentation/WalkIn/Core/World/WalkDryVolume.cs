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

        void OnEnable()
        {
            registeredScene = gameObject.scene;
            if (!registeredScene.IsValid()) return;
            Shape = GetComponent<Collider>();
            if (!byScene.TryGetValue(registeredScene,out var list))
                byScene.Add(registeredScene,list=new List<WalkDryVolume>());
            if (!list.Contains(this)) list.Add(this);
        }

        void OnDisable()
        {
            if (!byScene.TryGetValue(registeredScene,out var list)) return;
            list.Remove(this);
            if (list.Count == 0) byScene.Remove(registeredScene);
        }

        public static bool Contains(Scene scene,Vector3 point)
        {
            if (!byScene.TryGetValue(scene,out var list)) return false;
            foreach (var volume in list)
            {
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
