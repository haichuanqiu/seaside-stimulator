using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    internal sealed partial class VineGeometry
    {
        // One vertex stream and one draw. Different index ranges select rows
        // of the same petal. All buffers below are scratch space for Render.
        readonly List<int> fine=new(),medium=new(),coarse=new(),packed=new();
        readonly List<ushort> narrow=new();
        internal Bounds Flowers=>flowers;
        internal bool HasPetals=>hasPetals;
        bool hasPetals;
        Bounds flowers;

        void BeginPetals()
        {
            narrow.Clear();fine.Clear();medium.Clear();coarse.Clear();packed.Clear();distant.Clear();
            hasPetals=false;
        }

        // The two poles and the widest rib are permanent. Each extra rib
        // slides into the corresponding three vertices of an adjacent rib.
        // Numbering is in eighths, independent of the maximum detail of a bud.
        void Bract(Vector3 start,Vector3 dir,Vector3 side,Vector3 normal,float length,Color32 pigment,float travel)
        {
            if(!hasPetals){flowers=new Bounds(start,Vector3.zero);hasPetals=true;}
            flowers.Encapsulate(start);
            int stride=length<.023f?4:length<.052f?2:1;
            var fold=Vector3.Cross(dir,side);
            if(Vector3.Dot(fold,normal)<0)fold=-fold;
            var left=(normal+side*.31f).normalized;
            var right=(normal-side*.31f).normalized;
            float twist=Vector3.Dot(side,new Vector3(.095f,-.093f,.061f));
            // A steep throat opens into a spreading shoulder, then the lip
            // turns away from the flower axis. Vary the arch without new RNG.
            float arch=.142f+twist*.29f;
            const float curl=.086f;
            // Broad shoulders low on the bract and a drawn-out apex. A
            // shallow valley at the vein gives the two paper wings a fold.
            float breadth=.403f+.31f*twist;
            // All rows on one margin need the same correction, including
            // the ones sliding onto a surviving row. Store the half-span
            // in 2 mm steps and the starting level in the old +/-1 field.
            int Span(float x)=>Mathf.Clamp(Mathf.RoundToInt(x*500),-63,63)+63;
            var halfSpan=side*(length*breadth);
            int margin=Span(halfSpan.x)|(Span(halfSpan.y)<<7)|(Span(halfSpan.z)<<14)|((stride/2)<<21);
            int root=Vertex(start,normal,pigment,0,0,travel,2);
            for(int k=stride;k<8;k+=stride)
            {
                float t=k*.125f;
                float arc=4*t*(1-t);
                float width=length*breadth*Mathf.Sqrt(arc)*(1.19f-.39f*t)*(1-.23f*t*t*t);
                var rib=start+length*(dir*(.97f*t)+side*(twist*(arc*.43f+.32f*t))+fold*(arch*arc-curl*t*t*t));
                float wave=(k%3-1)*.027f;
                var roll=fold*(length*arc*(.135f-.10f*t+wave));
                var skew=fold*(length*arc*(twist*(2*t-1)+wave*.84f));
                // Let the highlights follow the turned margins; the packed
                // bend axis still controls the lengthwise arch at every LOD.
                var bent=dir*(twist*(.7f-1.4f*t));
                Vertex(rib-side*width+roll-skew,(left+bent).normalized,pigment,-margin,t,travel,2);
                Vertex(rib,normal,pigment,0,t,travel,2);
                Vertex(rib+side*(width*(.93f+twist*.47f))+roll+skew,(right-bent).normalized,pigment,margin,t,travel,2);
            }
            int tip=Vertex(start+length*(dir*.97f-fold*curl+side*(twist*.32f)),normal,pigment,0,1,travel,2);
            flowers.Encapsulate(vertices[tip].position);

            // UV1.xyz is the surviving position. The integer part of |w|
            // stores the bend axis (3 x 7 bits) and arch (1 bit). Quarter
            // steps in the fraction remain exact in a 32-bit float.
            int Pack(float x)=>Mathf.RoundToInt(x*63)+63;
            int axis=Pack(dir.x)|(Pack(dir.y)<<7)|(Pack(dir.z)<<14)|(arch>.142f?1<<21:0);
            var fixedRib=new Vector4(0,0,0,axis);
            vertices[root].collapse=fixedRib;
            for(int k=stride;k<8;k+=stride)
            {
                int target=k==1?2:k==7?6:4;
                int index=root+1+3*(target/stride-1);
                float code=k==4?axis:(axis+target*.125f)*((k&1)==1?-1:1);
                for(int j=0;j<3;j++)
                {
                    var point=vertices[index+j].position;
                    vertices[root+1+3*(k/stride-1)+j].collapse=new Vector4(point.x,point.y,point.z,code);
                }
            }
            vertices[tip].collapse=fixedRib;
            Strip(fine,root,tip,1);
            Strip(medium,root,tip,Mathf.Max(1,2/stride));
            Strip(coarse,root,tip,4/stride);
        }

        static void Strip(List<int> list,int root,int tip,int step)
        {
            int a=root+1+(step-1)*3;
            list.Add(root);list.Add(a);list.Add(a+1);
            list.Add(root);list.Add(a+1);list.Add(a+2);
            for(int b=a+step*3;b<tip;b+=step*3)
            {
                for(int j=0;j<2;j++)
                {
                    list.Add(a+j);list.Add(b+j);list.Add(a+j+1);
                    list.Add(a+j+1);list.Add(b+j);list.Add(b+j+1);
                }
                a=b;
            }
            list.Add(a);list.Add(tip);list.Add(a+1);
            list.Add(a+1);list.Add(tip);list.Add(a+2);
        }

        void PackLevels()
        {
            packed.AddRange(fine);packed.AddRange(triangles);
            if(hasPetals)
            {
                // Adjacent levels share the unchanged scaffold.
                packed.AddRange(medium);packed.AddRange(triangles);packed.AddRange(coarse);
            }
            else packed.AddRange(distant);
            if(vertexCount<65535)
                foreach(int index in packed)narrow.Add((ushort)index);
        }

        internal void Upload(Mesh mesh,SubMeshDescriptor[] levels)
        {
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices;
            mesh.SetVertexBufferParams(vertexCount,layout);
            mesh.SetVertexBufferData(vertices,0,0,vertexCount,0,flags);
            mesh.SetIndexBufferParams(packed.Count,vertexCount<65535?IndexFormat.UInt16:IndexFormat.UInt32);
            if(vertexCount<65535)mesh.SetIndexBufferData(narrow,0,0,narrow.Count,flags);
            else mesh.SetIndexBufferData(packed,0,0,packed.Count,flags);
            mesh.subMeshCount=1;
            mesh.bounds=bounds;
            SubMeshDescriptor Level(int start,int count)=>new SubMeshDescriptor(start,count+triangles.Count)
                {bounds=this.bounds,vertexCount=this.vertexCount};
            levels[0]=Level(0,fine.Count);
            levels[2]=default;
            if(distant.Count>0)
            {
                levels[2]=new SubMeshDescriptor(triangles.Count,distant.Count)
                    {bounds=bounds,vertexCount=vertexCount};
            }
            if(!hasPetals)return;
            levels[1]=Level(fine.Count,medium.Count);
            levels[2]=Level(fine.Count+triangles.Count+medium.Count,coarse.Count);
        }
    }

    internal sealed partial class VineTile
    {
        readonly SubMeshDescriptor[] levels=new SubMeshDescriptor[3];
        int activeLevel;
        bool hasPetals;
        Bounds flowers;

        void SelectLevel(Mesh mesh,int level)
        {
            if(activeLevel==level)return;
            mesh.SetSubMesh(0,levels[level],MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
            activeLevel=level;
        }

        static readonly int Morph=Shader.PropertyToID("_VineMorph");
        static MaterialPropertyBlock block;
        float lastMorph=-1,lastFade;
        internal void UpdateDetail(Vector3 eye,float zoom,bool orthographic,float fade)
        {
            if(!renderer || !renderer.enabled)return;
            float d=orthographic?zoom:Mathf.Sqrt(flowers.SqrDistance(eye))*zoom;
            float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,1.82f,d))+
                         Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.86f,4.68f,d));
            // Switch only inside the fully collapsed plateaus. Small hysteresis
            // also prevents index range churn when the player stands still.
            // Only the permanent row of the bract has final fold targets.
            int level=fade>0 || d>=(activeLevel==2?4.69f:4.87f)?2:
                      d>=(activeLevel==0?2.02f:1.84f)?1:0;
            if(hasPetals)SelectLevel(mesh,level);
            else amount=0;
            if(amount==lastMorph && lastFade==fade)return;
            lastMorph=amount;
            lastFade=fade;
            block??=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetFloat(Morph,amount);
            block.SetFloat(VineCanopy.Fade,fade);
            renderer.SetPropertyBlock(block);
        }
    }
}
