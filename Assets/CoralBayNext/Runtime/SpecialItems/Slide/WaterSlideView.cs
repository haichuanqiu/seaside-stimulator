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
        public Material surfaceMaterial,sideMaterial,stepMaterial; Mesh mesh;string last;
        public void Sync(SlideNode node,WaterSlideDefinition definition)
        {
            var signature=new StringBuilder(node.width.ToString("R",CultureInfo.InvariantCulture));
            foreach(var point in node.points)signature.Append('|').Append(point.x.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(point.y.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(point.z.ToString("R",CultureInfo.InvariantCulture));
            string key=signature.ToString();if(key==last)return;last=key;
            var samples=new List<Vector3>();var p=node.points;
            for(int i=0;i<p.Count-1;i++)
            {
                var a=p[Mathf.Max(0,i-1)];var b=p[i];var c=p[i+1];var d=p[Mathf.Min(p.Count-1,i+2)];int count=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(b,c)/.2f),8,128);
                for(int j=i==0?0:1;j<=count;j++){float t=j/(float)count,t2=t*t,t3=t2*t;samples.Add((2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*t3)*.5f);}
            }
            var walkSlide=GetComponent<WalkSlide>();if(!walkSlide)walkSlide=gameObject.AddComponent<WalkSlide>();walkSlide.SetPath(samples);
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int slot){int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});triangles[slot].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
            for(int i=0;i<samples.Count-1;i++)
            {
                var a=samples[i]+Vector3.up*.27f;var b=samples[i+1]+Vector3.up*.27f;var tangent=b-a;tangent.y=0;if(tangent.sqrMagnitude<.0001f)tangent=Vector3.forward;var side=Vector3.Cross(Vector3.up,tangent.normalized)*node.width*.5f;
                Quad(a-side,b-side,b+side,a+side,0);
                foreach(int sign in new[]{-1,1}){var off=side*sign;var thick=side.normalized*(sign*.12f);var up=Vector3.up*.5f;Quad(a+off,b+off,b+off+up,a+off+up,1);Quad(b+off+thick,a+off+thick,a+off+thick+up,b+off+thick+up,1);Quad(a+off+up,b+off+up,b+off+thick+up,a+off+thick+up,1);}
            }
            var top=samples[0]+Vector3.up*.27f;var forward=samples[1]-samples[0];forward.y=0;forward=forward.sqrMagnitude>.0001f?forward.normalized:Vector3.forward;var stepSide=Vector3.Cross(Vector3.up,forward)*node.width*.5f;float height=Mathf.Max(.4f,top.y);int steps=Mathf.Clamp(Mathf.CeilToInt(height/.22f),2,60);
            for(int i=0;i<steps;i++){float t=(i+1f)/steps;var center=top-forward*(1-t)*2-Vector3.up*(1-t)*height;var depth=forward*.16f;Quad(center-stepSide-depth,center-stepSide+depth,center+stepSide+depth,center+stepSide-depth,2);}
            if(mesh)Destroy(mesh);mesh=new Mesh{name="Water slide surface"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateNormals();mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh=mesh;GetComponent<MeshRenderer>().sharedMaterials=new[]{surfaceMaterial,sideMaterial,stepMaterial};var collider=GetComponent<MeshCollider>();collider.sharedMesh=null;collider.sharedMesh=mesh;
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
}
