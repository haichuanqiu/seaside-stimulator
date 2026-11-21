using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairView : MonoBehaviour
    {
        GameObject geometry;
        Vector3[] points;
        float width;
        float geometryScale;

        // Walk In uses a 1.75 m tall capsule with a 0.28 m radius.
        const float HeadClearance = 2.10f;
        const float SideClearance = .40f;
        const float MaxStepRise = .28f;

        internal static Vector3 Evaluate(Vector3[] p, float t)
        {
            var a = Vector3.Lerp(p[0], p[1], t);
            var b = Vector3.Lerp(p[1], p[2], t);
            var c = Vector3.Lerp(p[2], p[3], t);
            return Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
        }

        public void Present(BezierStairNode stair, Material material)
        {
            float scale = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
            if (points != null && width == stair.width && geometryScale == scale && points.SequenceEqual(stair.points)) return;
            geometryScale = scale;
            points = (Vector3[])stair.points.Clone();
            width = stair.width;
            if (geometry)
            {
                geometry.SetActive(false);
                geometry.transform.SetParent(null, false);
                Destroy(geometry);
            }
            geometry = new GameObject("Stair Geometry");
            geometry.transform.SetParent(transform, false);

            float length = Vector3.Distance(points[0], points[1]) + Vector3.Distance(points[1], points[2])
                + Vector3.Distance(points[2], points[3]);
            float maxVerticalDerivative = 3f * Mathf.Max(
                Mathf.Abs(points[1].y - points[0].y),
                Mathf.Max(Mathf.Abs(points[2].y - points[1].y), Mathf.Abs(points[3].y - points[2].y)));
            int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(length / .3f,
                maxVerticalDerivative * scale / MaxStepRise)), 1, 128);
            var start = points[0];
            for (int i = 1; i <= steps; i++)
            {
                var end = Evaluate(points, i / (float)steps);
                var run = Vector3.ProjectOnPlane(end - start, Vector3.up);
                if (run.sqrMagnitude > .000001f)
                {
                    var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    step.name = "Tread";
                    step.transform.SetParent(geometry.transform, false);
                    var center = (start + end) * .5f;
                    center.y = end.y - .1f;
                    step.transform.localPosition = center;
                    step.transform.localRotation = Quaternion.LookRotation(run);
                    step.transform.localScale = new Vector3(width, .2f, run.magnitude + .06f);
                    step.GetComponent<Renderer>().sharedMaterial = material;
                    if (points[3].y > points[0].y)
                        AddClearance(start, end, run, i == steps);
                }
                start = end;
            }

        }

        void AddClearance(Vector3 start, Vector3 end, Vector3 run, bool atLanding)
        {
            // Cut the actual slabs reached by the clearance above each tread.
            // Keep the lower floor intact and leave solid floor ahead of the last step.
            float bottom = Mathf.Max(points[0].y + .02f / geometryScale, end.y - .18f / geometryScale);
            float top = end.y + HeadClearance / geometryScale;
            if (top <= bottom) return;

            float padding = SideClearance / geometryScale;
            float front = atLanding ? 0f : padding;
            var center = (start + end) * .5f + run.normalized * ((front - padding) * .5f);
            center.y = (bottom + top) * .5f;

            var opening = new GameObject("Stair Floor Clearance");
            opening.transform.SetParent(geometry.transform, false);
            opening.transform.localPosition = center;
            opening.transform.localRotation = Quaternion.LookRotation(run);

            var box = opening.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(width + 2f * padding, top - bottom, run.magnitude + padding + front);
            var cutter = opening.AddComponent<RuntimeNegativeSpace>();
            cutter.volume = box;
            cutter.floorOpening = true;
        }
    }
}
