using System.Linq;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BezierStairView : MonoBehaviour
    {
        GameObject geometry;
        Vector3[] points;
        int[] turns;
        Mesh landingMesh, walkMesh;
        readonly List<int> treadSpans = new();
        readonly List<int> walkQuadSpans = new();
        internal int? HitFlight(RaycastHit hit)
        {
            if (hit.collider is not MeshCollider collider || !landingMesh || (collider.sharedMesh != landingMesh && collider.sharedMesh != walkMesh) ||
                hit.triangleIndex < 0) return null;
            // BuildLandings emits six quad faces per tread or landing, in collider triangle order.
            return collider.sharedMesh==walkMesh ? walkQuadSpans[hit.triangleIndex/2] : treadSpans[hit.triangleIndex/12];
        }
        internal StairLandingLayout Layout { get; private set; }
        float width;
        float geometryScale;
        HouseRoomConnectivity clearanceHouse;
        Matrix4x4 clearancePose;

        // Allow the 1.93 m Walk In capsule and its radius to pass the slab edge.
        const float HeadClearance = 2.50f;
        const float SideClearance = .05f;
        const float LongitudinalClearance = .40f;
        const float MaxStepRise = .28f;
        internal const float TreadThickness=.2f;

        internal static Vector3 EvaluateSpan(Vector3[] controls, int span, float t)
        {
            return BezierStairNode.Evaluate(controls, span, t);
        }

        bool indoor;
        internal int FloorIndex { get; private set; }
        public void Present(float stairWidth, Material material, Vector3[] resolved, bool inside, RibbonBezierPath path = null,int floorIndex=0)
        {
            float scale = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
            var cornerTurns = path?.Points.Select(p => p.rightAngleTurn).ToArray() ?? System.Array.Empty<int>();
            if (points != null && width == stairWidth && geometryScale == scale && indoor == inside && FloorIndex==floorIndex &&
                points.SequenceEqual(resolved) && turns.SequenceEqual(cornerTurns)) return;
            turns = cornerTurns;
            geometryScale = scale;
            indoor = inside;
            SyncClearanceHouse(true);
            FloorIndex=floorIndex;
            points = (Vector3[])resolved.Clone();
            width = stairWidth;
            if (geometry)
            {
                geometry.SetActive(false);
                geometry.transform.SetParent(null, false);
                Release(geometry);
            }
            Release(walkMesh);
            walkMesh=null;
            Release(landingMesh);
            landingMesh = null;
            treadSpans.Clear();
            walkQuadSpans.Clear();
            geometry = new GameObject("Stair Geometry");
            geometry.transform.SetParent(transform, false);
            Layout = turns.Any(turn => turn != 0) ? new StairLandingLayout(points,turns,width) : null;
            if (Layout != null)
            {
                BuildLandings(material);
                return;
            }
            var sections=new List<(Vector3 center,Vector3 forward)>();
            ForEachTread(points, scale, (start, end, run, last) =>
            {
                var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = "Tread";
                step.transform.SetParent(geometry.transform, false);
                step.transform.localPosition = Center(start, end, scale);
                step.transform.localRotation = Quaternion.LookRotation(run);
                step.transform.localScale = new Vector3(width, TreadThickness/scale, run.magnitude + .06f/scale);
                step.GetComponent<Renderer>().sharedMaterial = material;
                if(inside)
                {
                    if(sections.Count==0)sections.Add((start,run.normalized));
                    else
                    {
                        var previous=sections[^1];
                        sections[^1]=(previous.center,(previous.forward+run.normalized).normalized);
                    }
                    sections.Add((end,run.normalized));
                    step.GetComponent<Collider>().enabled=false;
                }
                if (inside && Mathf.Abs(points[^1].y - points[0].y) > .001f) AddClearance(start, end, run, last,width);
            });
            if(sections.Count>1)
            {
                var ramp=new List<Vector3>();
                Vector3 Edge(int i,float side)=>sections[i].center+Vector3.Cross(Vector3.up,sections[i].forward)*(side*width*.5f);
                for(int i=1;i<sections.Count;i++)
                    ramp.AddRange(new[]{Edge(i-1,-1),Edge(i,-1),Edge(i,1),Edge(i-1,1)});
                BuildWalkSurface(ramp);
            }
        }

        static void Release(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
        void OnEnable() => SyncClearanceHouse(true);
        void LateUpdate() => SyncClearanceHouse(false);
        void OnDisable()
        {
            if (clearanceHouse) clearanceHouse.OpeningsChanged();
        }
        void OnDestroy(){Release(landingMesh);Release(walkMesh);}

        void SyncClearanceHouse(bool geometryChanged)
        {
            var house = indoor ? GetComponentInParent<HouseRoomConnectivity>(true) : null;
            if (house != clearanceHouse && clearanceHouse) clearanceHouse.OpeningsChanged();
            if (house)
            {
                var pose = house.ToHouse(transform);
                if (geometryChanged || house != clearanceHouse || pose != clearancePose)
                    house.OpeningsChanged();
                clearancePose = pose;
            }
            clearanceHouse = house;
        }

        void BuildWalkSurface(List<Vector3> quads)
        {
            var vertices=new List<Vector3>();
            var triangles=new List<int>();
            var down=Vector3.down*(TreadThickness/geometryScale);
            for(int i=0;i<quads.Count;i+=4)
            {
                var a=quads[i];var b=quads[i+1];var c=quads[i+2];var d=quads[i+3];
                void Face(Vector3 p,Vector3 q,Vector3 r,Vector3 s)
                {
                    int n=vertices.Count;
                    vertices.AddRange(new[]{p,q,r,s});
                    triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                    walkQuadSpans.Add(Layout!=null ? treadSpans[i/4] : -1);
                }
                Face(a,b,c,d);
                Face(d+down,c+down,b+down,a+down);
                Face(b,a,a+down,b+down);
                Face(d,c,c+down,d+down);
                if(i==0)Face(a,d,d+down,a+down);
                if(i+4==quads.Count)Face(c,b,b+down,c+down);
            }
            walkMesh=new Mesh {name="Stair walking surface",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            walkMesh.SetVertices(vertices);
            walkMesh.SetTriangles(triangles,0);
            geometry.AddComponent<MeshCollider>().sharedMesh=walkMesh;
        }

        void BuildLandings(Material material)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                uv.Add(Vector2.zero); uv.Add(Vector2.up); uv.Add(Vector2.one); uv.Add(Vector2.right);
                triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
            }
            bool cutFloor = indoor && Mathf.Abs(points[^1].y-points[0].y) > .001f;
            void ClearFloor(StairLandingLayout.Section start,StairLandingLayout.Section end,bool last)
            {
                if (!cutFloor) return;
                var run = Vector3.ProjectOnPlane(end.center-start.center,Vector3.up);
                AddClearance(start.center,end.center,run,last,2f*Mathf.Max(start.right.magnitude,end.right.magnitude));
            }
            var ramp=new List<Vector3>();
            var down = Vector3.down*(TreadThickness/geometryScale);
            Layout.Build(geometryScale,MaxStepRise,indoor,(start,end,last,span) =>
            {
                treadSpans.Add(span);
                var a = start.Edge(-1); var b = end.Edge(-1);
                var c = end.Edge(1); var d = start.Edge(1);
                if(indoor)ramp.AddRange(new[]{a,b,c,d});
                a.y = d.y = end.center.y;
                Face(a,b,c,d);
                Face(d+down,c+down,b+down,a+down);
                Face(a,d,d+down,a+down);
                Face(b,a,a+down,b+down);
                Face(c,b,b+down,c+down);
                Face(d,c,c+down,d+down);
                ClearFloor(start,end,last);
            });
            if (vertices.Count == 0) return;
            landingMesh = new Mesh { name = "Stair flights and landings",
                indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            landingMesh.SetVertices(vertices);
            landingMesh.SetUVs(0,uv);
            landingMesh.SetTriangles(triangles,0);
            landingMesh.RecalculateNormals();
            geometry.AddComponent<MeshFilter>().sharedMesh = landingMesh;
            geometry.AddComponent<MeshRenderer>().sharedMaterial = material;
            if(indoor)BuildWalkSurface(ramp);
            else geometry.AddComponent<MeshCollider>().sharedMesh = landingMesh;
        }

        internal static Vector3 Center(Vector3 start, Vector3 end,float scale=1f) =>
            new Vector3((start.x + end.x) * .5f, end.y - TreadThickness*.5f/scale, (start.z + end.z) * .5f);

        internal static void ForEachTread(Vector3[] points, float scale,
            System.Action<Vector3, Vector3, Vector3, bool> visit)
        {
            const int samples = 64;
            var distances = new float[samples + 1];
            for (int span = 0; span < (points.Length - 1) / 3; span++)
            {
                int k = span * 3;
                var a = points[k];
                var b = points[k+1];
                var c = points[k+2];
                var d = points[k+3];
                Vector3 Point(float t) => BezierPath.EvaluateCubic(a,b,c,d,t);
                var previous = a;
                for (int sample = 1; sample <= samples; sample++)
                {
                    var point = Point(sample / (float)samples);
                    distances[sample] = distances[sample - 1] + Vector3.ProjectOnPlane(point - previous, Vector3.up).magnitude;
                    previous = point;
                }
                float length = distances[samples];
                int steps = Mathf.Clamp(Mathf.CeilToInt(scale * Mathf.Max(length / .3f, Mathf.Abs(d.y - a.y) / MaxStepRise)), 1, 128);
                var start = a;
                int station = 1;
                for (int i = 1; i <= steps; i++)
                {
                    float fraction = i / (float)steps;
                    float distance = length * fraction;
                    while (station < samples && distances[station] < distance) station++;
                    float substep = Mathf.InverseLerp(distances[station-1], distances[station], distance);
                    var end = i == steps ? d : Point((station - 1 + substep) / samples);
                    end.y = Mathf.Lerp(a.y, d.y, fraction);
                    var run = Vector3.ProjectOnPlane(end - start, Vector3.up);
                    if (run.sqrMagnitude > .000001f) visit(start,end,run,i == steps && k+3 == points.Length-1);
                    start = end;
                }
            }
        }

        void AddClearance(Vector3 start, Vector3 end, Vector3 run, bool last,float clearWidth)
        {
            if (run.sqrMagnitude < .000001f) return;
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
            box.size = new Vector3(clearWidth + 2f * padding, run.magnitude + back + front, top - bottom);
            var cutter = opening.AddComponent<RuntimeNegativeSpace>();
            cutter.volume = box;
            cutter.floorOpening = true;
            cutter.cutSupportingDeck = true;
        }
    }
}
