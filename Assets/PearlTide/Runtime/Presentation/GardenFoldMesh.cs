using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Collapse rows of the existing strips, never sample a subset of the canopy.
    // A triangle whose indices coincide at the end of the fold can be discarded.
    internal sealed partial class GardenFoldMesh
    {
        readonly Mesh source;
        readonly bool palm;
        readonly int[] map,indices;
        readonly List<Vector4> uv=new(),form=new();
        readonly List<Vector3> spans=new();
        readonly Vector3[] positions,normals;
        readonly Color32[] colors;

        internal GardenFoldMesh(Mesh mesh,bool palm)
        {
            source=mesh;
            this.palm=palm;
            indices=source.triangles;
            positions=source.vertices;
            normals=source.normals;
            colors=source.colors32;
            map=new int[positions.Length];
            for(int i=0;i<map.Length;i++)map[i]=i;
            source.GetUVs(0,uv);
            source.GetUVs(2,form);
            if(palm)source.GetUVs(1,spans);
        }

        // Young palms interleave blades with the spine. Identify their guide
        // rows by width, independently of the spine's triangle indices.
        void Blades(bool juvenile)
        {
            if(uv.Count==0 || spans.Count==0)return;
            // The juvenile stem and blades share a mesh. Its sparse fans
            // show both sides of the central fold even at a distance.
            int stride=juvenile?1:2;
            for(int i=0;i+11<map.Length;i++)
            {
                if(uv[i].z<=0 || uv[i].x!=0 || uv[i].y!=-1 || uv[i+11].y!=1)continue;
                // One extra bend for hanging fronds. The curved lip matters
                // most in profile. Spears need their first full-width row.
                bool bend=uv[i].z<uv[i+3].z*.5f || uv[i].w>.69f*spans[i].magnitude;
                Grid(i,4,3,3,stride);
                if(bend || juvenile)
                    for(int j=0;j<3;j++)map[i+3+j]=map[i+6+j]=i+3+j/stride*stride;
                i+=11;
            }
        }

        // Find contiguous strips (each triangle extends an index interval).
        void FindStrips()
        {
            var end=new int[map.Length];
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                int first=Math.Min(a,Math.Min(b,c));
                end[first]=Math.Max(end[first],Math.Max(a,Math.Max(b,c)));
            }
            bool juvenile=false;
            for(int start=0;start<map.Length;)
            {
                int last=start;
                for(int i=start;i<=last;i++)last=Math.Max(last,end[i]);
                int count=last-start+1;
                if(palm && start==0 && count==13*10+1 && uv.Count>0)
                {
                    juvenile=true;
                    Grid(start,13,10,2);
                }
                else if(palm)Palm(start,count);
                else Garden(start,count);
                start=last+1;
            }
            if(palm)Blades(juvenile);
        }

        void Grid(int start,int rows,int columns,int step,int across=1)
        {
            for(int r=0;r<rows;r++)
            {
                int row=Math.Min(rows-1,(r+step/2)/step*step);
                if(r==rows-1)row=r;
                for(int c=0;c<columns;c++)
                    map[start+r*columns+c]=start+row*columns+c/across*across;
            }
        }

        void Palm(int start,int count)
        {
            // Mature stem: three rings per scar. Preserve the curve,
            // the two terminal rings and the cap. Fruit stays on the stem.
            if(count==73*12+1 && uv.Count==0)Grid(start,73,12,6);
            else if(count==48 && (uv.Count==0 || uv[start].z==0))Grid(start,6,8,2,2);
            else if(count==96 && uv.Count>0 && uv[start].z==0)Grid(start,8,12,2,2);
            else if(count==39 && uv.Count>0 && uv[start].z==0)Grid(start,13,3,2);
        }

        void Garden(int start,int count)
        {
            if(uv.Count==0 || form.Count==0)return;
            float kind=uv[start].z;
            if(count==6 && uv[start+1].y==uv[start].y)
                Grid(start,3,2,2); // one bent atlas card
            else if(kind==4 && count==12)Grid(start,6,2,3);
            else if(form[start].w>.5f && count==15)Grid(start,5,3,2,2);
            else if(kind<0)
            {
                // Bark strips repeat the seam vertex. Keep both ends of
                // every ring and leave the textured seam intact.
                int width=1;
                while(width<count && uv[start+width].y==uv[start].y)width++;
                if(width>=4 && count%width==0 && count/width>=3)
                    Grid(start,count/width,width,2);
            }
            else if(count==20 && kind==0 && uv[start].x<0)
                Grid(start,10,2,2);
        }

        static List<T> Pick<T>(IList<T> input,List<int> kept)
        {
            var result=new List<T>(kept.Count);
            foreach(int i in kept)result.Add(input[i]);
            return result;
        }

        internal bool Build(float span,out Mesh folded,out Mesh distant)
        {
            folded=distant=null;
            if(normals.Length!=map.Length || colors.Length!=map.Length)return false;
            FindStrips();
            var kept=new List<int>();
            var compact=new int[map.Length];
            for(int i=0;i<map.Length;i++)
            {
                if(map[map[i]]!=map[i])return false;
                if(i==map[i]){compact[i]=kept.Count;kept.Add(i);}
            }
            var triangles=new List<int>();
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=map[indices[i]],b=map[indices[i+1]],c=map[indices[i+2]];
                if(a==b || a==c || b==c)continue;
                triangles.Add(compact[a]);triangles.Add(compact[b]);triangles.Add(compact[c]);
            }
            if(triangles.Count==0 || triangles.Count>=indices.Length)return false;

            // Only the transitional mesh carries the endpoint attributes.
            // Fold in guide space so wind, contact and the shadow pass all
            // follow the same surviving vertex before switching indices.
            folded=UnityEngine.Object.Instantiate(source);
            folded.name=source.name+" (fold)";
            var point=new List<Vector4>(map.Length);
            var axis=new List<Vector4>(map.Length);
            var tint=new List<Vector4>(map.Length);
            foreach(int j in map)
            {
                Vector3 p=positions[j],n=normals[j];
                Vector4 tex=uv.Count==0?default:uv[j];
                point.Add(new Vector4(p.x,p.y,p.z,tex.x));
                axis.Add(new Vector4(n.x,n.y,n.z,tex.y));
                Color c=colors[j];
                tint.Add(new Vector4(c.r,c.g,c.b,palm?(form.Count==0?0:form[j].x):c.a));
            }
            folded.SetUVs(4,point);
            folded.SetUVs(5,axis);
            folded.SetUVs(6,tint);
            // Negative w selects the first, guide-space fold.
            var center=source.bounds.center;
            var bounds=new Vector4[map.Length];
            Array.Fill(bounds,new Vector4(center.x,center.y,center.z,-span));
            folded.SetUVs(7,bounds);
            folded.bounds=source.bounds;

            distant=new Mesh{name=source.name+" (distant)"};
            distant.SetVertices(Pick(positions,kept));
            distant.SetNormals(Pick(normals,kept));
            distant.SetColors(Pick(colors,kept));
            if(source.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Tangent))
                distant.SetTangents(Pick(source.tangents,kept));
            if(uv.Count>0)distant.SetUVs(0,Pick(uv,kept));
            if(form.Count>0)distant.SetUVs(2,Pick(form,kept));
            if(!palm)source.GetUVs(3,spans);
            if(spans.Count>0)distant.SetUVs(palm?1:3,Pick(spans,kept));
            distant.SetTriangles(triangles,0,false);
            distant.bounds=source.bounds;
            return true;
        }
    }
}
