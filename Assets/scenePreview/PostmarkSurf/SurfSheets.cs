using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    // One small dynamic mesh for all the curved, two-sided sheets around
    // the board. Emissions keep their world-space trajectory after release.
    sealed class SurfSheets
    {
        const int Capacity=24, Across=10, Rows=8;
        const int VertexCount=(Across+1)*(Rows+1), IndexCount=Across*Rows*6;
        struct Sheet
        {
            public Vector3 root, stream, jet, wing, feedPoint;
            public bool tailFed;
            public float age, life, seed;
        }
        readonly Sheet[] sheets=new Sheet[Capacity];
        readonly Vector3[] vertices=new Vector3[Capacity*VertexCount];
        readonly Vector4[] uv=new Vector4[Capacity*VertexCount];
        readonly int[] indices=new int[Capacity*IndexCount];
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        int count;

        public SurfSheets(Transform parent,Material material)
        {
            const string label="Board splashes";
            var child=parent.Find(label);
            if(!child)
            {
                var go=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
                go.hideFlags=HideFlags.DontSave;
                go.layer=parent.gameObject.layer;
                child=go.transform;
                child.SetParent(parent,false);
            }
            var filter=child.GetComponent<MeshFilter>();
            mesh=filter.sharedMesh;
            if(!mesh)
            {
                mesh=new Mesh {name=label,hideFlags=HideFlags.DontSave};
                mesh.MarkDynamic();
                filter.sharedMesh=mesh;
            }
            renderer=child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.enabled=false;
            int i=0;
            for(int k=0;k<Capacity;k++)
            for(int row=0;row<Rows;row++)
            for(int col=0;col<Across;col++)
            {
                int a=k*VertexCount+row*(Across+1)+col,b=a+Across+1;
                indices[i++]=a; indices[i++]=b; indices[i++]=a+1;
                indices[i++]=b; indices[i++]=b+1; indices[i++]=a+1;
            }
        }

        public void Dispose()
        {
            if(mesh)Object.Destroy(mesh);
            if(renderer)Object.Destroy(renderer.gameObject);
        }

        public void Clear()
        {
            count=0;
            renderer.enabled=false;
        }

        public void Cast(Vector3 root,Vector3 stream,Vector3 jet,Vector3 wing,float life,float seed,bool tailFed)
        {
            if(count==Capacity)return;
            sheets[count++]=new Sheet
            {
                root=root,stream=stream,jet=jet,life=life,seed=seed,
                tailFed=tailFed,feedPoint=root,wing=wing
            };
        }

        public void Step(float dt,Vector3 tail,bool feeding)
        {
            if(count==0)return;
            var local=renderer.transform.worldToLocalMatrix;
            int live=0;
            for(int n=0;n<count;n++)
            {
                var s=sheets[n];
                s.age+=dt;
                if(s.age>=s.life)continue;
                float age=s.age/s.life;
                if(s.tailFed && feeding && age<.48f)s.feedPoint=tail;
                sheets[live]=s;
                int vertex=live++*VertexCount;
                // Younger rows are still fed by the moving rail. Older rows
                // fan out and fall independently, opening a gap at the root.
                float feed=Min(s.age,.37f*s.life);
                var tip=s.root+s.jet*s.age-Vector3.up*(9.1f*s.age*s.age);
                for(int row=0;row<=Rows;row++)
                {
                    float t=row/(float)Rows;
                    float delay=feed*(1-t);
                    float flight=s.age-delay;
                    float reach=flight*(.58f+.42f*t);
                    var centre=s.root+s.stream*delay+s.jet*reach;
                    centre.y-=9.1f*flight*flight;
                    float width=.038f+reach;
                    if(s.tailFed)
                    {
                        // The top edge flies freely. The base follows the
                        // measured tail arc until the sheet tears away.
                        centre=Vector3.Lerp(s.feedPoint,tip,t)
                            +((s.root-s.feedPoint)*.62f+Vector3.up*(9.1f*s.age*s.age))*(t*(1-t));
                        reach=s.age*t;
                        width=.018f+reach*(1.52f-.52f*t);
                    }
                    for(int col=0;col<=Across;col++)
                    {
                        float u=col/(float)Across, side=2*u-1;
                        var p=centre+s.wing*(side*width);
                        p+=s.jet*(reach*(.12f*side*(s.seed-.5f)-.18f*side*side));
                        vertices[vertex]=local.MultiplyPoint3x4(p);
                        // Offset U distinguishes sheet vertices from drop quads
                        // while sharing the same spray material and palette.
                        uv[vertex++]=new Vector4(2+u,t,age,s.seed);
                    }
                }
            }
            count=live;
            renderer.enabled=count>0;
            if(count==0)return;
            bool resize=mesh.vertexCount!=count*VertexCount;
            if(resize)mesh.Clear();
            mesh.SetVertices(vertices,0,count*VertexCount);
            mesh.SetUVs(0,uv,0,count*VertexCount);
            if(resize)mesh.SetTriangles(indices,0,count*IndexCount,0);
        }
    }
}
