using System.Collections.Generic;
using UnityEngine;
using Sample=PearlTide.Model.Buildings.ClimbingVinePart.Sample;

namespace PearlTide.Presentation
{
    // Short-lived view state. The living mesh is already in its final form.
    // Only changed joints get a pose, shared by every LOD and shadow pass.
    internal sealed class VineStroke
    {
        struct Shoot
        {
            public int parent;
            public Vector3 a,b;
            public bool fresh;
            public float delay;
        }

        static readonly int Active=Shader.PropertyToID("_StrokeActive");
        static readonly int Pose=Shader.PropertyToID("_VinePose");
        readonly MaterialPropertyBlock block=new();
        readonly Renderer renderer;
        readonly List<Renderer> targets=new();
        internal void Include(Renderer target)=>targets.Add(target);
        readonly bool feed;
        readonly int[] slots;
        readonly List<Shoot> shoots=new();
        Texture2D texture;
        readonly Vector4[] poses;
        readonly Vector3[] ends;
        readonly float duration;
        const int Width=64; // matches VineCanopy.shader
        internal int[] Slots=>slots;

        public VineStroke(Renderer renderer,IReadOnlyList<Sample> before,List<Sample> after,bool feed,VineBrush brush)
        {
            this.renderer=renderer;
            Include(renderer);
            this.feed=feed;
            slots=new int[after.Count];
            // Feed appends to the tree. Shears split and renumber it, so match
            // surviving segments by endpoints instead of their old indices.
            Dictionary<(Vector3,Vector3),byte> old=null;
            if(!feed && before!=null)
            {
                old=new();
                foreach(var b in before)
                    if(b.parent>=0)old[(before[b.parent].point,b.point)]=b.thinning;
            }

            float longest=0;
            for(int i=1;i<after.Count;i++)
            {
                var end=after[i];
                if(end.parent<0)continue;
                var a=after[end.parent].point;
                bool fresh=feed && i>=(before?.Count??0);
                if(feed && !fresh && before[i].foliage==end.foliage && before[i].thinning==end.thinning)continue;
                if(old!=null && old.TryGetValue((a,end.point),out byte thinning) && thinning==end.thinning)
                {
                    old.Remove((a,end.point));
                    continue;
                }
                int parent=slots[end.parent]==0?-1:(slots[end.parent]-1)/3;
                float delay=0;
                if(fresh && parent>=0 && shoots[parent].fresh)
                {
                    var p=shoots[parent];
                    delay=p.delay+Mathf.Clamp((p.b-p.a).magnitude,.09f,.4f);
                }
                longest=Mathf.Max(longest,delay);
                slots[i]=1+shoots.Count*3;
                shoots.Add(new Shoot{a=a,b=end.point,parent=parent,delay=delay,fresh=fresh});
            }
            if(!feed && before!=null)MakeClippings(before,old,brush);
            duration=feed?.84f:.59f;
            if(shoots.Count==0)return;
            // Cap propagation for very long strokes. Newly exposed shoots
            // spread in parallel from their own live parents.
            for(int i=0;i<shoots.Count;i++)
            {
                var s=shoots[i];
                s.delay=s.delay*.38f/Mathf.Max(1.25f,longest)+.028f*Mathf.Repeat(i*.618f,1);
                shoots[i]=s;
            }
            ends=new Vector3[shoots.Count];
            int height=(shoots.Count*3+Width)/Width;
            poses=new Vector4[Width*height];
        }

        void Bind()
        {
            texture=new Texture2D(Width,poses.Length/Width,TextureFormat.RGBAFloat,false,true)
                {name="Bougainvillea brush poses",filterMode=FilterMode.Point,hideFlags=HideFlags.HideAndDontSave};
            SetPose(texture,1);
        }

        void SetPose(Texture2D map,float active)
        {
            foreach(var target in targets)
            {
                if(!target)continue;
                target.GetPropertyBlock(block);
                block.SetTexture(Pose,map);
                block.SetFloat(Active,active);
                target.SetPropertyBlock(block);
            }
        }

        // A single overshoot with a soft landing and zero velocity at rest.
        static float Open(float t)
        {
            t=Mathf.Clamp01(t)-1;
            return 1+t*t*(2.55f*t+1.55f);
        }
        static Vector4 PoseAt(Vector3 offset,float scale)=>new(offset.x,offset.y,offset.z,scale);
        public bool Tick(float time)
        {
            if(!renderer || time>=duration)return false;
            if(clippings)Flutter(time);
            if(poses==null)return true;
            if(!texture)Bind();
            for(int i=0;i<shoots.Count;i++)
            {
                var s=shoots[i];
                float t=time-s.delay;
                var parent=s.parent<0?s.a:ends[s.parent];
                float extend=s.fresh?Mathf.SmoothStep(0,1,t/.125f):1;
                ends[i]=Vector3.Lerp(parent,s.b,extend);
                int k=1+3*i;
                poses[k]=PoseAt(parent*(1-extend),extend);
                var mid=(s.a+s.b)*.5f;
                var pivot=(parent+ends[i])*.5f;
                float leaf,bloom;
                if(s.fresh)
                {
                    leaf=Open((t-.07f)/.29f);
                    bloom=Open((t-.129f)/.30f);
                }
                else
                {
                    // The surviving foliage springs back at the cut. Feeding
                    // an existing shoot gives it a smaller outward pulse.
                    float u=Mathf.Clamp01(t/.36f);
                    float kick=Mathf.Sin(2*Mathf.PI*u)*(1-u)*(1-u);
                    leaf=1+(feed?.16f:-.25f)*kick;
                    bloom=1+(feed?.23f:-.30f)*kick;
                }
                poses[k+1]=PoseAt(pivot-mid*leaf,leaf);
                poses[k+2]=PoseAt(pivot-mid*bloom,bloom);
            }
            texture.SetPixelData(poses,0);
            texture.Apply(false,false);
            return true;
        }

        public void Dispose()
        {
            if(texture){SetPose(Texture2D.blackTexture,0);Object.Destroy(texture);}
            if(clippings)Object.Destroy(clippings);
        }

        // One tiny temporary mesh, even if the entire canopy was clipped.
        // Keep the flakes close to the actual cuts rather than the cursor.
        Mesh clippings;
        Vector3[] origins,points;
        void MakeClippings(IReadOnlyList<Sample> before,Dictionary<(Vector3,Vector3),byte> old,VineBrush brush)
        {
            var sources=new List<(Vector3 point,Vector3 outward)>();
            var root=renderer.transform;
            var target=root.InverseTransformPoint(brush.Center);
            foreach(var b in before)
            {
                if(b.parent<0)continue;
                var a=before[b.parent].point;
                if(!old.ContainsKey((a,b.point)))continue;
                var d=b.point-a;
                float u=Mathf.Clamp01(Vector3.Dot(target-a,d)/Mathf.Max(.00001f,d.sqrMagnitude));
                var point=root.TransformPoint(a+u*d);
                if((point-brush.Center).sqrMagnitude>brush.Radius*brush.Radius)continue;
                // Start at the visible crown, not inside the woody core.
                var outward=root.TransformVector(b.normal.normalized);
                float lift=Mathf.Min(.54f,.045f+1.53f*ClimbingVine.Reach(b.foliage)*b.Strength);
                sources.Add((point+outward*lift,outward.normalized));
            }
            if(sources.Count==0)return;
            int count=Mathf.Clamp(sources.Count+2,3,11);
            origins=new Vector3[count];
            outwardDirections=new Vector3[count];
            points=new Vector3[count*5];
            var colors=new Color32[points.Length];
            var normals=new Vector3[points.Length];
            var indices=new int[count*12];
            int[] fan={0,1,2,0,2,3,0,3,4,0,4,1};
            for(int j=0;j<count;j++)
            {
                (origins[j],outwardDirections[j])=sources[j*sources.Count/count];
                var c=j%3==1?new Color32(107,183,61,255):new Color32(253,91,163,255);
                for(int k=0;k<5;k++)
                {
                    normals[5*j+k]=Vector3.up;
                    colors[5*j+k]=k==2?Color32.Lerp(c,Color.white,.42f):c;
                }
                for(int k=0;k<12;k++)indices[12*j+k]=5*j+fan[k];
            }
            clippings=new Mesh{name="Bougainvillea clippings",hideFlags=HideFlags.HideAndDontSave};
            clippings.vertices=points;
            clippings.normals=normals;
            clippings.colors32=colors;
            clippings.triangles=indices;
        }

        Vector3[] outwardDirections;
        void Flutter(float time)
        {
            for(int i=0;i<origins.Length;i++)
            {
                float t=Mathf.Clamp01((time-.017f*(i%4))/.52f);
                float phase=i*2.4f;
                var side=new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
                var p=origins[i]+outwardDirections[i]*(.19f*t*(2-t))+
                    side*(t*(.12f+.045f*(i%4)))+Vector3.up*(t*(.39f+.075f*(i%3)-.89f*t));
                float size=(.044f+.013f*(i%3))*Mathf.SmoothStep(0,1,t*7)*Mathf.SmoothStep(0,1,(1-t)*2.3f);
                float spin=t*6+phase;
                var x=side*size;
                var y=(Vector3.up*Mathf.Cos(spin)+Vector3.Cross(side,Vector3.up)*Mathf.Sin(spin))*size;
                int k=5*i;
                points[k]=p;
                points[k+1]=p+x*.68f;
                points[k+2]=p+y;
                points[k+3]=p-x*.68f;
                points[k+4]=p-y*.85f+Vector3.up*size*.31f;
            }
            clippings.vertices=points;
            clippings.RecalculateBounds();
            var rp=new RenderParams(renderer.sharedMaterial){layer=renderer.gameObject.layer,worldBounds=clippings.bounds};
            Graphics.RenderMesh(rp,clippings,0,Matrix4x4.identity);
        }
    }
}
