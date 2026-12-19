using UnityEngine;
using Bone = UnityEngine.HumanBodyBones;

namespace CoralBayNext.Presentation
{
    // Only the torso and head displace the canopy. Strokes and kicks pass through it.
    internal sealed class AnemoneContact
    {
        const int Capacity = 2; // Matches BubbleTipAnemone.shader
        static readonly int Count = Shader.PropertyToID("_ContactCount");
        static readonly int Region = Shader.PropertyToID("_ContactRegion");
        static readonly int Range = Shader.PropertyToID("_ContactRange");
        static readonly int Starts = Shader.PropertyToID("_ContactStarts");
        static readonly int Axes = Shader.PropertyToID("_ContactAxes");
        readonly Vector4[] starts = new Vector4[Capacity], axes = new Vector4[Capacity];
        readonly (Transform from, Transform to, float radius, float extension)[] parts =
            new (Transform, Transform, float, float)[Capacity];
        Animator rig;
        Bounds influence;
        Vector4 region, range;
        float maxRadius;
        int count;
        bool active;

        void SetRig(Animator animator)
        {
            rig = animator;
            count = 0;
            maxRadius = 0;
            void Add(Bone from, Bone to, float radius, float extension = 0)
            {
                var a = rig.GetBoneTransform(from);
                var b = rig.GetBoneTransform(to);
                if (!a || !b) return;
                parts[count++] = (a, b, radius, extension);
                maxRadius = Mathf.Max(maxRadius, radius);
            }
            Add(Bone.Hips, Bone.Neck, .215f);
            Add(Bone.Neck, Bone.Head, .165f, .135f);
        }

        internal void Sample(Animator animator)
        {
            active = animator && animator.isHuman && animator.isActiveAndEnabled;
            if (!active) return;
            if (animator != rig) SetRig(animator);
            Bounds bounds = default;
            for (int i = 0; i < count; i++)
            {
                var (from, to, radius, extension) = parts[i];
                Vector3 a = from.position, d = to.position - a;
                if (extension > 0) d += d.normalized * extension;
                starts[i] = new Vector4(a.x, a.y, a.z, radius);
                axes[i] = new Vector4(d.x, d.y, d.z, 1f / Mathf.Max(1e-8f, d.x*d.x + d.z*d.z));
                if (i == 0) bounds = new Bounds(a, Vector3.zero);
                else bounds.Encapsulate(a);
                bounds.Encapsulate(a + d);
            }
            var c = bounds.center;
            var e = bounds.extents;
            region = new Vector4(c.x, c.z, e.x, e.z);
            range = new Vector4(bounds.min.y, maxRadius, 0, 0);
            // Tiles already contain the full stem reach. Pad for the approach to the body.
            influence = bounds;
            influence.Expand(new Vector3(3, 1.2f, 3));
        }

        internal void Bind(MaterialPropertyBlock block, Bounds tile)
        {
            int n = active && influence.Intersects(tile) ? count : 0;
            block.SetInteger(Count, n);
            if (n == 0) return;
            block.SetVector(Region, region);
            block.SetVector(Range, range);
            block.SetVectorArray(Starts, starts);
            block.SetVectorArray(Axes, axes);
        }
    }
}
