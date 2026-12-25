using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
{
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class WaterSlideView:MonoBehaviour
    {
        public Material surfaceMaterial,sideMaterial,stepMaterial; Mesh mesh, collisionMesh;string last;
        static int SegmentSamples(Vector3 start, Vector3 end) =>
            Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start,end)/.2f),8,128);

        public void Sync(SlideNode node,WaterSlideDefinition definition)
        {
            var controls=node.path.GetControlPoints();
            BezierStairNode.SimplifyControls(controls,node.path,true,true);
            Present(controls,node.width);
        }
        internal void Present(Vector3[] controls,float width)
        {
            float scale=Mathf.Max(.001f,Mathf.Abs(transform.lossyScale.x));
            var signature=new StringBuilder(width.ToString("R",CultureInfo.InvariantCulture));
            signature.Append('|').Append(scale.ToString("R",CultureInfo.InvariantCulture));
            foreach(var point in controls)signature.Append('|').Append(point.ToString("R"));
            string key=signature.ToString();if(key==last)return;last=key;
            var samples=new List<Vector3>();
            for(int k=0;k+3<controls.Length;k+=3)
            {
                int count=SegmentSamples(controls[k],controls[k+3]);
                for(int j=k==0?0:1;j<=count;j++)
                    samples.Add(BezierStairNode.Evaluate(controls,k/3,j/(float)count));
            }
            var walkSlide=GetComponent<WalkSlide>();if(!walkSlide)walkSlide=gameObject.AddComponent<WalkSlide>();walkSlide.SetPath(samples,width);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
            // Walk around the shell from the left inner lip, across the bed, and back underneath.
            const int bowlSegments = 24, lipSegments = 6;
            const float depthOfBowl = .5f;
            float wall=.075f/scale;
            float halfWidth = width * .5f;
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
            walkSlide.SetStairFoot(samples[0]+Vector3.up*.27f);
            if(mesh)Destroy(mesh);mesh=new Mesh{name="Water slide surface"};if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateNormals();mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh=mesh;GetComponent<MeshRenderer>().sharedMaterials=new[]{surfaceMaterial,sideMaterial,stepMaterial};
            // Keep the ride shell selectable and give the walker a continuous stair slope.
            var hitVertices = vertices;
            var hitTriangles = new List<int>(triangles[0]);
            hitTriangles.AddRange(triangles[1]);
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
