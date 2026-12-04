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

        // Allow the 1.93 m Walk In capsule and its radius to pass the slab edge.
        const float HeadClearance = 2.50f;
        const float SideClearance = .05f;
        const float LongitudinalClearance = .40f;
        const float MaxStepRise = .28f;

        internal static Vector3 EvaluateSpan(Vector3[] controls, int span, float t)
        {
            return BezierStairNode.Evaluate(controls, span, t);
        }

        bool indoor;
        public void Present(float stairWidth, Material material, Vector3[] resolved, bool inside)
        {
            float scale = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
            if (points != null && width == stairWidth && geometryScale == scale && indoor == inside && points.SequenceEqual(resolved)) return;
            geometryScale = scale;
            indoor = inside;
            points = (Vector3[])resolved.Clone();
            width = stairWidth;
            if (geometry)
            {
                geometry.SetActive(false);
                geometry.transform.SetParent(null, false);
                Destroy(geometry);
            }
            geometry = new GameObject("Stair Geometry");
            geometry.transform.SetParent(transform, false);

            ForEachTread(points, scale, inside, (start, end, run, last) =>
            {
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = "Tread";
                step.transform.SetParent(geometry.transform, false);
                step.transform.localPosition = Center(start, end);
                step.transform.localRotation = Quaternion.LookRotation(run);
                step.transform.localScale = new Vector3(width, .2f, run.magnitude + .06f);
                step.GetComponent<Renderer>().sharedMaterial = material;
                if (inside && Mathf.Abs(points[^1].y - points[0].y) > .001f) AddClearance(start, end, run, last);
            });
        }

        internal static Vector3 Center(Vector3 start, Vector3 end) =>
            new Vector3((start.x + end.x) * .5f, end.y - .1f, (start.z + end.z) * .5f);

        internal static void ForEachTread(Vector3[] points, float scale, bool inside,
            System.Action<Vector3, Vector3, Vector3, bool> visit)
        {
            for (int span = 0; span < (points.Length - 1) / 3; span++)
            {
                int k = span * 3;
                var a = points[k];
                var b = points[k+1];
                var c = points[k+2];
                var d = points[k+3];
                float length = Vector3.Distance(a,b) + Vector3.Distance(b,c) + Vector3.Distance(c,d);
                float rise = d.y - a.y;
                float maxSlope = 3f * Mathf.Max(Mathf.Abs(b.y-a.y), Mathf.Max(Mathf.Abs(c.y-b.y), Mathf.Abs(d.y-c.y)));
                bool monotone = (b.y-a.y)*rise >= 0 && (c.y-b.y)*rise >= 0 && (d.y-c.y)*rise >= 0 && (rise != 0 || maxSlope == 0);
                float verticalSteps = (!inside && monotone ? Mathf.Abs(rise) : maxSlope) * scale / MaxStepRise;
                // A flat curved run still needs treads that follow its bends.
                bool curved = length - Vector3.Distance(a,d) > .01f;
                int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(inside || curved ? length / .3f : 0, verticalSteps)),1,128);
                var start = a;
                for (int i = 1; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    if (!inside && monotone && i < steps && Mathf.Abs(rise) > .0001f)
                    {
                        float level = Mathf.Lerp(a.y,d.y,t);
                        float low = 0f, high = 1f;
                        for (int pass = 0; pass < 16; pass++)
                        {
                            float middle = (low + high) * .5f;
                            if ((EvaluateSpan(points,span,middle).y - level) * rise < 0f) low = middle;
                            else high = middle;
                        }
                        t = (low + high) * .5f;
                    }
                    var end = EvaluateSpan(points,span,t);
                    var run = Vector3.ProjectOnPlane(end - start, Vector3.up);
                    if (run.sqrMagnitude > .000001f) visit(start,end,run,i == steps && k+3 == points.Length-1);
                    start = end;
                }
            }
        }

        void AddClearance(Vector3 start, Vector3 end, Vector3 run, bool last)
        {
            // Cut the actual slabs reached by the clearance above each tread.
            // Keep the lower floor intact, but provide capsule clearance at both landings.
            float lowerLanding = Mathf.Min(points[0].y, points[^1].y);
            float bottom = Mathf.Max(lowerLanding + .02f / geometryScale, Mathf.Min(start.y, end.y) - .18f / geometryScale);
            float top = Mathf.Max(start.y, end.y) + HeadClearance / geometryScale;
            if (top <= bottom) return;

            float padding = SideClearance / geometryScale;
            float along = LongitudinalClearance / geometryScale;
            bool ascending = points[^1].y > points[0].y;
            // Do not remove the upper landing beyond the final tread.
            float front = ascending ? Mathf.Min(along, Mathf.Max(0, Vector3.Dot(points[^1]-end,run.normalized))) : along;
            float back = ascending ? along : Mathf.Min(along, Mathf.Max(0, Vector3.Dot(start-points[0],run.normalized)));
            if (ascending && last) front = 0;
            var center = (start + end) * .5f + run.normalized * ((front - back) * .5f);
            center.y = (bottom + top) * .5f;

            var opening = new GameObject("Stair Floor Clearance");
            opening.transform.SetParent(geometry.transform, false);
            opening.transform.localPosition = center;
            // Negative-space deck cutters project local X/Y along local Z.
            opening.transform.localRotation = Quaternion.LookRotation(Vector3.up, run.normalized);

            var box = opening.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(width + 2f * padding, run.magnitude + back + front, top - bottom);
            var cutter = opening.AddComponent<RuntimeNegativeSpace>();
            cutter.volume = box;
            cutter.floorOpening = true;
            cutter.cutSupportingDeck = true;
        }
    }
}
