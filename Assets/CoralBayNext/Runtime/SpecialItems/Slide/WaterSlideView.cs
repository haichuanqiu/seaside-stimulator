using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class WaterSlideView:MonoBehaviour
    {
        [SerializeField, Range(30f, 49f)] float stairAngle = 48f;
        public Material surfaceMaterial,sideMaterial,stepMaterial; Mesh mesh, collisionMesh;string last;
        static int SegmentSamples(Vector3 start, Vector3 end) =>
            Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start,end)/.2f),8,128);

        static Vector3 Sample(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float t2=t*t,t3=t2*t;
            return (2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*t3)*.5f;
        }

        (Vector3 top, Vector3 foot, Vector3 forward, float height, float run) StairGeometry(Vector3 entry, Vector3 next)
        {
            var top = entry + Vector3.up*.27f;
            var forward = Vector3.ProjectOnPlane(next-entry,Vector3.up).normalized;
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            float height = Mathf.Max(.4f,top.y);
            float run = height / Mathf.Tan(stairAngle * Mathf.Deg2Rad);
            return (top,top-forward*run-Vector3.up*height,forward,height,run);
        }

        internal Vector3 NewSlideStairFoot()
        {
            var points = new SlideNode().points;
            var next = Sample(points[0],points[0],points[1],points[2],1f/SegmentSamples(points[0],points[1]));
            return transform.localRotation * Vector3.Scale(transform.localScale, StairGeometry(points[0],next).foot) + transform.localPosition;
        }
        public void Sync(SlideNode node,WaterSlideDefinition definition)
        {
            var signature=new StringBuilder(node.width.ToString("R",CultureInfo.InvariantCulture));
            signature.Append('|').Append(stairAngle.ToString("R",CultureInfo.InvariantCulture));
            foreach(var point in node.points)signature.Append('|').Append(point.x.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(point.y.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(point.z.ToString("R",CultureInfo.InvariantCulture));
            string key=signature.ToString();if(key==last)return;last=key;
            var samples=new List<Vector3>();var p=node.points;
            for(int i=0;i<p.Count-1;i++)
            {
                var a=p[Mathf.Max(0,i-1)];var b=p[i];var c=p[i+1];var d=p[Mathf.Min(p.Count-1,i+2)];int count=SegmentSamples(b,c);
                for(int j=i==0?0:1;j<=count;j++) samples.Add(Sample(a,b,c,d,j/(float)count));
            }
            var walkSlide=GetComponent<WalkSlide>();if(!walkSlide)walkSlide=gameObject.AddComponent<WalkSlide>();walkSlide.SetPath(samples,node.width);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int slot){int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});triangles[slot].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
            // Walk around the shell from the left inner lip, across the bed, and back underneath.
            const int bowlSegments = 24, lipSegments = 6;
            const float depthOfBowl = .5f, wall = .075f;
            float halfWidth = node.width * .5f;
            var profile = new List<Vector2>();
            var materialSlots = new List<int>();
            for (int j = 0; j <= bowlSegments; j++)
            {
                float angle = Mathf.PI * (j / (float)bowlSegments - .5f);
                profile.Add(new Vector2(halfWidth*Mathf.Sin(angle), depthOfBowl*(1-Mathf.Cos(angle))));
                materialSlots.Add(j >= 3 && j < bowlSegments-3 ? 0 : 1);
            }
            void AddLip(int sign)
            {
                for (int j = 1; j < lipSegments; j++)
                {
                    float angle = Mathf.PI * j / lipSegments;
                    profile.Add(new Vector2(sign*(halfWidth+wall*.5f)-wall*.5f*Mathf.Cos(angle),
                        depthOfBowl+wall*.5f*Mathf.Sin(angle)));
                    materialSlots.Add(1);
                }
            }
            AddLip(1);
            int outerStart = profile.Count;
            for (int j = bowlSegments; j >= 0; j--)
            {
                float angle = Mathf.PI * (j / (float)bowlSegments - .5f);
                var outward = new Vector2(depthOfBowl*Mathf.Sin(angle), -halfWidth*Mathf.Cos(angle)).normalized;
                profile.Add(profile[j] + wall*outward);
                materialSlots.Add(1);
            }
            AddLip(-1);
            int stride = profile.Count;
            var sideAxis = Vector3.right;
            float distance = 0;
            for (int i = 0; i < samples.Count; i++)
            {
                var tangent = (samples[Mathf.Min(i+1,samples.Count-1)] - samples[Mathf.Max(i-1,0)]).normalized;
                var horizontalSide = Vector3.Cross(Vector3.up,tangent);
                if (horizontalSide.sqrMagnitude > .000001f) sideAxis = horizontalSide.normalized;
                var upAxis = Vector3.Cross(tangent,sideAxis).normalized;
                var center = samples[i] + Vector3.up*.27f;
                if (i > 0) distance += Vector3.Distance(samples[i-1],samples[i]);
                for (int j = 0; j < stride; j++)
                {
                    var point = profile[j];
                    vertices.Add(center + sideAxis*point.x + upAxis*point.y);
                    uv.Add(new Vector2(j/(float)stride,distance));
                    if (i == 0) continue;
                    int a = (i-1)*stride+j, b = (i-1)*stride+(j+1)%stride;
                    var faces = triangles[materialSlots[j]];
                    faces.Add(a); faces.Add(a+stride); faces.Add(b);
                    faces.Add(b); faces.Add(a+stride); faces.Add(b+stride);
                }
            }
            // Give each cut end its own vertices for a flat face across the wall thickness.
            void Cap(int ring, bool entrance)
            {
                int start = vertices.Count;
                for (int j=0; j<stride; j++) { vertices.Add(vertices[ring*stride+j]); uv.Add(profile[j]); }
                void Face(int a,int b,int c)
                {
                    triangles[1].Add(start+a);
                    triangles[1].Add(start+(entrance ? b : c));
                    triangles[1].Add(start+(entrance ? c : b));
                }
                for (int j=0; j<bowlSegments; j++)
                {
                    int outer = outerStart+bowlSegments-j;
                    Face(j,j+1,outer);
                    Face(j+1,outer-1,outer);
                }
                for (int j=bowlSegments+1; j<outerStart; j++) Face(bowlSegments,j,j+1);
                int leftOuter = outerStart+bowlSegments;
                for (int j=leftOuter+1; j<stride; j++) Face(leftOuter,j,(j+1)%stride);
            }
            Cap(0,true);
            Cap(samples.Count-1,false);
            var (top, foot, forward, height, run) = StairGeometry(samples[0],samples[1]);
            walkSlide.SetStairFoot(foot);
            var stepSide = Vector3.Cross(Vector3.up,forward)*halfWidth;
            int steps = Mathf.Clamp(Mathf.CeilToInt(height/.16f),2,256);
            float tread = run / steps;
            int shellVertexCount = vertices.Count;
            for (int i=0; i<steps; i++)
            {
                var front = foot + forward*(i*tread) + Vector3.up*(height*(i+1)/steps);
                var a = front-stepSide;
                var b = a+forward*tread;
                var d = front+stepSide;
                var c = d+forward*tread;
                var drop=Vector3.down*.055f;
                Quad(a,b,c,d,2); Quad(d+drop,c+drop,b+drop,a+drop,2);
                Quad(a+drop,b+drop,b,a,2); Quad(d,c,c+drop,d+drop,2);
                Quad(a+drop,a,d,d+drop,2); Quad(b,b+drop,c+drop,c,2);
            }
            if(mesh)Destroy(mesh);mesh=new Mesh{name="Water slide surface"};if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateNormals();mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh=mesh;GetComponent<MeshRenderer>().sharedMaterials=new[]{surfaceMaterial,sideMaterial,stepMaterial};
            // Keep the ride shell selectable and give the walker a continuous stair slope.
            var hitVertices = vertices.GetRange(0,shellVertexCount);
            var hitTriangles = new List<int>(triangles[0]);
            hitTriangles.AddRange(triangles[1]);
            int start = hitVertices.Count;
            hitVertices.AddRange(new[]{foot-stepSide,top-stepSide,top+stepSide,foot+stepSide});
            hitTriangles.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
            var collider = GetComponent<MeshCollider>();
            collider.sharedMesh = null;
            if (collisionMesh) Destroy(collisionMesh);
            collisionMesh = new Mesh{name="Water slide walking surface",indexFormat=mesh.indexFormat};
            collisionMesh.SetVertices(hitVertices);
            collisionMesh.SetTriangles(hitTriangles,0);
            collider.sharedMesh = collisionMesh;
        }
        void OnDestroy()
        {
            if(mesh) Destroy(mesh);
            if(collisionMesh) Destroy(collisionMesh);
        }
    }
}
