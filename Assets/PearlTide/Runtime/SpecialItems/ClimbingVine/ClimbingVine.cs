using System.Collections.Generic;
using System.Threading;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    // The pot is a baked prefab. Only its canopy needs to be reconstructed from the document.
    public enum VineSpecies { Bougainvillea, Monstera, Jade, Garden }
    public sealed class ClimbingVine : MonoBehaviour, IBuildingItemViewPart
    {
        public static readonly Vector3 Bud=new(0,.50f,0);
        internal static float Reach(byte tier)=>tier switch
        {
            1=>.058f,2=>.116f,3=>.16f,4=>.208f,5=>.266f,6=>.326f,_=>0
        };
        VineCanopy canopy;
        public MeshFilter growth;
        Mesh mesh;
        MeshRenderer branches;
        CancellationTokenSource pending;
        ClimbingVinePart resume;
        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
            if(resume==null)return;
            Rebuild(resume);
            resume=null;
        }
        VineStroke stroke;
        Coroutine animationRoutine;
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=BeforeCamera;
            EndStroke();
        }
        void BeforeCamera(ScriptableRenderContext context,Camera camera)
        {
            if(canopy==null || !mesh || !growth || !camera)return;
            if(!branches)branches=growth.GetComponent<MeshRenderer>();
            if(!branches || !branches.enabled || (camera.cullingMask & (1<<branches.gameObject.layer))==0)return;
            canopy.UpdateDetail(camera);
        }
        void OnDestroy()
        {
            canopy?.Dispose();
            if(mesh)Destroy(mesh);
        }

        void EndStroke()
        {
            pending?.Cancel();
            pending=null;
            if(stroke==null)return;
            if(animationRoutine!=null)StopCoroutine(animationRoutine);
            animationRoutine=null;
            stroke.Dispose();
            stroke=null;
        }

        // Only a committed tool stroke enters here. Loading and history replay
        // always bind the finished geometry, even halfway through a flourish.
        internal void ApplyBrush(ItemNode item,bool feed,VineBrush brush)
        {
            EndStroke();
            var data=item.Get<ClimbingVinePart>();
            if(!branches)branches=growth.GetComponent<MeshRenderer>();
            if(isActiveAndEnabled && branches && data!=null && brush!=null)
                stroke=new VineStroke(branches,canopy?.Samples,data.samples,feed,brush);
            resume=null;
            // Keep small seedlings immediate. For full canopies only the
            // final buffer upload belongs on the frame that displays them.
            if(stroke!=null && data.samples.Count>=96 && Application.platform!=RuntimePlatform.WebGLPlayer)
            {
                resume=(ClimbingVinePart)data.Copy();
                pending=new CancellationTokenSource();
                BuildStroke(resume,pending);
                return;
            }
            Rebuild(data);
            if(stroke!=null)animationRoutine=StartCoroutine(Animate());
        }

        async void BuildStroke(ClimbingVinePart snapshot,CancellationTokenSource request)
        {
            try
            {
                EnsureMesh();
                await canopy.RenderAsync(snapshot,mesh,stroke,request.Token);
                if(request.IsCancellationRequested)return;
                growth.sharedMesh=mesh;
                animationRoutine=StartCoroutine(Animate());
            }
            catch(System.OperationCanceledException) when(request.IsCancellationRequested) { }
            catch(System.Exception error)
            {
                if(request.IsCancellationRequested)return;
                Debug.LogException(error,this);
                stroke?.Dispose();
                stroke=null;
                Rebuild(snapshot);
            }
            finally
            {
                if(pending==request){pending=null;resume=null;}
                request.Dispose();
            }
        }

        System.Collections.IEnumerator Animate()
        {
            float start=Time.unscaledTime;
            while(stroke.Tick(Time.unscaledTime-start))yield return null;
            stroke.Dispose();
            stroke=null;
            animationRoutine=null;
        }

        public void ApplyItem(ItemNode item)
        {
            EndStroke();
            resume=null;
            Rebuild(item.Get<ClimbingVinePart>());
        }

        void Rebuild(ClimbingVinePart data)
        {
            if(data==null || data.samples.Count<2)
            {
                growth.sharedMesh=null;
                canopy?.Dispose();
                canopy=null;
                return;
            }
            EnsureMesh();
            canopy.Render(data,mesh,stroke);
            growth.sharedMesh=mesh;
        }

        public VineSpecies species;
        void EnsureMesh()
        {
            if(!branches)branches=growth.GetComponent<MeshRenderer>();
            canopy??=new VineCanopy(branches,species);
            if(mesh)return;
            mesh=new Mesh{name="Bougainvillea canopy"};
            mesh.MarkDynamic();
        }

        public static Mesh PotMesh()
        {
            var b=new Geometry();
            var up=Vector3.up;
            b.Tube(Vector3.zero,up*.31f,.145f,.215f,16,0);
            b.Tube(up*.29f,up*.35f,.23f,.23f,16,0);
            b.Tube(up*.35f,up*.356f,.2f,.2f,16,1);
            b.Stick(up*.355f,Bud,.016f);
            for(int i=0;i<7;i++)
            {
                var dir=Quaternion.Euler(0,i*137,0)*Vector3.right;
                var p=Bud-up*(.09f-i*.018f);
                b.Stick(p,p+dir*.09f,.007f);
                b.Leaf(p+dir*.09f,dir,.061f,2+i%2);
            }
            var pot=new Mesh{name="Bougainvillea seedling"};
            b.Fill(pot);
            return pot;
        }

        sealed class Geometry
        {
            readonly List<Vector3> vertices=new();
            readonly List<int>[] indices={new(),new(),new(),new(),new(),new(),new()};
            public void Fill(Mesh m)
            {
                m.Clear();
                m.indexFormat=vertices.Count>=65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                m.SetVertices(vertices);
                m.subMeshCount=indices.Length;
                for(int i=0;i<indices.Length;i++)m.SetTriangles(indices[i],i,false);
                m.RecalculateNormals();
                m.RecalculateBounds();
            }
            void Face(int slot,int a,int b,int c)
            {
                var list=indices[slot];list.Add(a);list.Add(b);list.Add(c);
            }
            public void Stick(Vector3 a,Vector3 b,float r)=>Tube(a,b,r,r,5,1);
            public void Tube(Vector3 a,Vector3 b,float r,float top,int sides,int slot)
            {
                var axis=(b-a).normalized;
                var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f ? Vector3.right:Vector3.up).normalized;
                var v=Vector3.Cross(axis,u);
                int first=vertices.Count;
                for(int j=0;j<sides;j++)
                {
                    float f=j*Mathf.PI*2/sides;
                    var radial=u*Mathf.Cos(f)+v*Mathf.Sin(f);
                    vertices.Add(a+radial*r);
                    vertices.Add(b+radial*top);
                    int n=first+2*j,next=first+2*((j+1)%sides);
                    Face(slot,n,next,n+1);Face(slot,n+1,next,next+1);
                    if(j>0 && j<sides-1)
                    {
                        Face(slot,first,next,n);Face(slot,first+1,n+1,next+1);
                    }
                }
            }
            public void Leaf(Vector3 p,Vector3 dir,float r,int slot)
            {
                int start=vertices.Count;
                var x=dir.normalized;
                var y=Vector3.Cross(x,Mathf.Abs(x.y)>.9f?Vector3.right:Vector3.up).normalized;
                var z=Vector3.Cross(x,y);
                vertices.Add(p+z*r*.46f);vertices.Add(p-z*r*.46f);
                vertices.Add(p+x*r);vertices.Add(p+y*r*.71f);
                vertices.Add(p-x*r);vertices.Add(p-y*r*.71f);
                for(int i=0;i<4;i++)
                {
                    int j=start+2+i,k=start+2+(i+1)%4;
                    Face(slot,start,j,k);Face(slot,start+1,k,j);
                }
            }

        }
    }
}
