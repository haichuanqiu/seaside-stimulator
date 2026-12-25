using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    internal sealed partial class VineGeometry
    {
        // This index range lives in the woody mesh, which already follows
        // every joint. No distant geometry is generated on camera movement.
        readonly List<int> distant=new();
        void DistantFace(int a,int b,int c)
        {
            distant.Add(a);distant.Add(b);distant.Add(c);
        }

        // Final geometry is the endpoint of the existing triangles. Keep the
        // triangle in pot space so unchanged tiles can contribute to one draw
        // even after clipping renumbers the joints and animation slots.
        internal struct Facet
        {
            internal Vector3 a,b,c;
            internal Color32 normal,color;
            internal int kind;
            internal Facet(Vector3 a,Vector3 b,Vector3 c,Vector3 n,Color32 color,int kind)
            {
                this.a=a;this.b=b;this.c=c;this.color=color;this.kind=kind;
                normal=EncodeNormal(n);
            }
        }
        static Color32 EncodeNormal(Vector3 n)=>new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1);
        readonly List<Facet> facets=new();
        void Merge(int index,Vector3 p,Color32 normal,Color32 color)
        {
            ref var v=ref vertices[index];
            // w still holds the near petal bend. Only the two poles and
            // central row survive the preceding folds, freeing their xyz.
            v.collapse=new Vector4(p.x,p.y,p.z,v.collapse.w);
            v.endNormal=normal;
            v.endColor=color;
        }
        // Two barycentric weights in twelfths, packed into the spare
        // normal byte. This represents corners, midpoints and centre exactly.
        const int CornerA=12,CornerB=12*16,CornerC=0,Centroid=(CornerA+CornerB+CornerC)/3;
        static readonly int[] cornersUV={CornerA,CornerB,CornerC};
        void Merge(int index,Vector3 p,in Facet face,int uv=Centroid)
        {
            var normal=face.normal;
            normal.a=(byte)(uv+1);
            Merge(index,p,normal,face.color);
        }
        void Pinch(int begin,int end,Vector3 p)
        {
            for(int i=begin;i<end;i++)Merge(i,p,EncodeNormal(vertices[i].normal),vertices[i].color);
        }

        void AppendFacet(in Facet f,int joint)
        {
            slot=joint==0?0:joint+f.kind-1;
            var n=new Vector3(f.normal.r,f.normal.g,f.normal.b)*(2f/255)-Vector3.one;
            int a=Vertex(f.a,n,f.color,0,0,0,f.kind);
            Vertex(f.b,n,f.color,0,0,0,f.kind);
            Vertex(f.c,n,f.color,0,0,0,f.kind);
            Merge(a,f.a,f,CornerA);Merge(a+1,f.b,f,CornerB);Merge(a+2,f.c,f,CornerC);
            DistantFace(a,a+1,a+2);
        }

        void AppendFacets(List<Spray> group,Spray[] cached)
        {
            for(int i=0;i<group.Count;i++)
                foreach(var face in cached[i].facets)AppendFacet(face,group[i].slot);
        }

        // Fold both margins onto one tapered leaf. The two shoulders and
        // tip survive. All other triangles become coplanar or degenerate.
        void MergeBlade(int first,int root,Vector3 start,Vector3 dir,Vector3 span,
                        Vector3 end,Vector3 n,Color32 color,float length,bool basal)
        {
            var basePoint=start+dir*(length*.105f);
            var face=new Facet(basePoint-span*1.32f,basePoint+span*1.32f,end,n,color,1);
            Pinch(first,root,start);
            const int baseUV=(CornerA+CornerB)/2;
            Merge(root,basePoint,face,baseUV);
            Merge(root+1,face.a,face,CornerA);Merge(root+2,face.b,face,CornerB);
            if(vertexCount-root==7)
            {
                Merge(root+3,basePoint,face,baseUV);
                Merge(root+4,face.a,face,CornerA);Merge(root+5,face.b,face,CornerB);
            }
            Merge(vertexCount-1,end,face,CornerC);
            if(basal)AppendFacet(face,slot);
            else facets.Add(face);
        }

        // Share edges between the three bracts. Their six folded halves
        // tile exactly one face with a common centre and three outer tips.
        readonly int[] petalRoots=new int[3],petalTips=new int[3];
        readonly Vector3[] corners=new Vector3[3];
        void MergeHead(Vector3 throat,Vector3 facing,Color32 rose)
        {
            // Estimate coverage from the two diagonals of each folded
            // bract. Blend face-on and oblique area so a tightly closed
            // bud does not flatten into a full-size open flower.
            float area2=0,height=0;
            for(int k=0;k<3;k++)
            {
                int rib=(petalRoots[k]+petalTips[k])/2;
                var tip=vertices[petalTips[k]].position-throat;
                var span=vertices[rib+1].position-vertices[rib-1].position;
                var area=Vector3.Cross(tip,span);
                area2+=.5f*(area.magnitude+Mathf.Abs(Vector3.Dot(area,facing)));
                height+=Vector3.Dot(vertices[rib].position-throat,facing);
                corners[k]=Vector3.ProjectOnPlane(tip,facing);
            }
            float triangle2=Vector3.Cross(corners[1]-corners[0],corners[2]-corners[0]).magnitude;
            float scale=Mathf.Sqrt(area2/Mathf.Max(triangle2,1e-9f));
            var center=throat+facing*(height/3);
            for(int k=0;k<3;k++)corners[k]=center+corners[k]*scale;
            var face=new Facet(corners[0],corners[1],corners[2],facing,rose,2);
            facets.Add(face);
            center=(face.a+face.b+face.c)/3;
            for(int k=0;k<3;k++)
            {
                int root=petalRoots[k],tip=petalTips[k],rib=(root+tip)/2;
                var outer=corners[k];
                Merge(root,center,face);
                int left=(k+2)%3,right=(k+1)%3;
                Merge(rib-1,(corners[left]+outer)*.5f,face,(cornersUV[left]+cornersUV[k])/2);
                Merge(rib,outer,face,cornersUV[k]);
                Merge(rib+1,(outer+corners[right])*.5f,face,(cornersUV[right]+cornersUV[k])/2);
                Merge(tip,outer,face,cornersUV[k]);
            }
        }

        // Collapse intervening cross-sections to the end of the span.
        // Reuse actual ring indices for the final double-sided strip.
        void FlattenRing(Ring ring,Vector3 center,Vector3 width,Vector3 normal,Color32 bark)
        {
            var encoded=EncodeNormal(normal);
            for(int i=0;i<ring.sides;i++)
                Merge(ring.first+i,center+(i<ring.sides/2?width:-width),encoded,bark);
        }
    }

    internal sealed partial class VineCanopy
    {
        Mesh stemMesh;
        int activeRange;
        float lastFade=-1;
        internal static readonly int Fade=Shader.PropertyToID("_VineDistanceFade");
        readonly MaterialPropertyBlock properties=new();

        void SetStemMesh(Mesh mesh)
        {
            stemMesh=mesh;
            activeRange=-1;
            mesh.SetSubMesh(0,stemLevels[0],MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
        }

        void SelectRange(int range)
        {
            if(range==activeRange)return;
            stemMesh.SetSubMesh(0,stemLevels[range],MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
            activeRange=range;
        }

        internal void UpdateDetail(Camera camera)
        {
            if(!stemMesh)return;
            var root=stem.transform;
            var scale=root.lossyScale;
            float largest=Mathf.Max(Mathf.Abs(scale.x),Mathf.Max(Mathf.Abs(scale.y),Mathf.Abs(scale.z)));
            // Start only once the nearest part of the vine is small. Keep
            // orthographic and zoomed views at equivalent projected sizes.
            float zoom=camera.orthographic?camera.orthographicSize/Mathf.Max(.001f,largest):
                Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            zoom/=IslandGameSession.DetailScale;
            var eye=root.InverseTransformPoint(camera.transform.position);
            float distance=camera.orthographic?zoom:Mathf.Sqrt(stemMesh.bounds.SqrDistance(eye))*zoom;
            float fade=stemLevels[2].indexCount==0?0:Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.5f,10.5f,distance));
            bool far=fade>=1;
            bool switched=activeRange<0 || (activeRange==2)!=far;
            SelectRange(far?2:0);
            if(fade!=lastFade)
            {
                stem.GetPropertyBlock(properties);
                properties.SetFloat(Fade,fade);
                stem.SetPropertyBlock(properties);
                lastFade=fade;
            }
            if(far && !switched)return;
            foreach(var tile in tiles.Values)
            {
                if(switched)tile.renderer.forceRenderingOff=far;
                if(!far)tile.UpdateDetail(eye,zoom,camera.orthographic,fade);
            }
        }
    }
}
