using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal interface IVerticalSlide
    {
        Vector3 HandlePosition { get; }
        float MaximumHeight { get; }
    }

    internal interface ISuspensionView
    {
        void BindSupports(BuildingMounts mounts, SuspensionAnchor[] ends);
    }

    internal sealed class BuildingMounts
    {
        internal Transform BuildSpace { get; }
        readonly Transform EnvironmentRoot;
        readonly IReadOnlyDictionary<string,GameObject> objects;

        internal BuildingMounts(Transform space, Transform environment, IReadOnlyDictionary<string,GameObject> objects)
        {
            BuildSpace = space;
            EnvironmentRoot = environment;
            this.objects = objects;
        }

        internal bool Pick(Ray ray, Transform exclude, out Transform support, out Vector3 point) =>
            MountableSurface.Pick(ray,EnvironmentRoot,BuildSpace,exclude,out support,out point);
        internal ItemNode CaptureSupports(ItemNode item)
        {
            if (item.Get<SuspensionPart>()?.ends?.Length != 2) return item;
            var copy = (ItemNode)item.Copy();
            RecordHammockPoints(new BuildingDocument { nodes = { copy } });
            return copy;
        }

        internal void RecordHammockPoints(BuildingDocument snapshot, HashSet<string> placed = null, BuildingDocument previous = null)
        {
            foreach (var node in snapshot.nodes)
            {
                if (node is not ItemNode bed || bed.Get<SuspensionPart>()?.ends?.Length != 2) continue;
                if (placed != null && !placed.Contains(bed.id) && previous?.Find(bed.id) is ItemNode saved && saved.Get<SuspensionPart>()?.ends?.Length == 2)
                {
                    bed.Ensure<SuspensionPart>().ends = (SuspensionAnchor[])saved.Get<SuspensionPart>()?.ends.Clone();
                    continue;
                }
                for (int i = 0; i < 2; i++)
                {
                    var end = bed.RequirePart<SuspensionPart>().ends[i];
                    var support = ResolveEnd(end);
                    if (support) end.worldPoint = support.TransformPoint(end.localPoint);
                    else if (!end.worldPoint.HasValue && objects.TryGetValue(node.id, out var root) && root)
                        end.worldPoint = root.transform.TransformPoint(end.fallback);
                    bed.RequirePart<SuspensionPart>().ends[i] = end;
                }
            }
        }

        internal WalkMountPoint WalkPoint(SuspensionAnchor end, Transform fallbackSpace, bool fixedFallback) =>
            new WalkMountPoint { support = ResolveEnd(end), localPoint = end.localPoint, fallbackSpace = fallbackSpace,
                fallback = end.fallback, fixedPoint = fixedFallback ? end.worldPoint : null };

        internal Transform ResolveEnd(SuspensionAnchor end)
        {
            if (!string.IsNullOrEmpty(end.nodeId))
                return objects.TryGetValue(end.nodeId, out var obj) && obj ? obj.transform : null;
            if (end.environmentPath == null) return null;
            var t = EnvironmentRoot;
            if (end.environmentPath.Length == 0) return t;
            foreach (var step in end.environmentPath.Split('/'))
            {
                int divider = step.IndexOf(':');
                if (!t || divider < 1 || !int.TryParse(step.Substring(0, divider), out int i) || i < 0 ||
                    i >= t.childCount) return null;
                t = t.GetChild(i);
                if (t.name != System.Uri.UnescapeDataString(step.Substring(divider + 1))) return null;
            }
            return t;
        }

        internal SuspensionAnchor DescribeEnd(Transform support, Vector3 point, Vector3 center)
        {
            var result = new SuspensionAnchor { fallback = point - center, worldPoint = point };
            var owner = support.GetComponentInParent<NodeView>();
            if (owner)
            {
                result.nodeId = owner.Id;
                result.localPoint = owner.transform.InverseTransformPoint(point);
            }
            else if (EnvironmentRoot && support.IsChildOf(EnvironmentRoot))
            {
                var path = new Stack<string>();
                for (var t = support; t != EnvironmentRoot; t = t.parent)
                    path.Push(t.GetSiblingIndex() + ":" + System.Uri.EscapeDataString(t.name));
                result.environmentPath = string.Join("/", path);
                result.localPoint = support.InverseTransformPoint(point);
            }
            return result;
        }

    }
}
