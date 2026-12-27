using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Collapse rows of the existing strips, never sample a subset of the canopy.
    // A triangle whose indices coincide at the end of the fold can be discarded.
    internal sealed class GardenFoldMesh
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
        // CoconutPalmImporter emits 13 three-vertex spine rows, two equal
        // runs of four-by-three leaflets and a terminal blade per frond.
        const int SpineSize=13*3, BladeSize=4*3, Sections=6;

        internal void JoinFronds(Mesh distant,float span,out Mesh joining,out Mesh ribbons)
        {
            joining=ribbons=null;
            if(!palm || uv.Count<SpineSize || form.Count==0 || spans.Count==0 ||
               form[0].x!=0 || form[SpineSize-1].x!=1 || uv[SpineSize-1].z!=0)return;

            var tangents=source.tangents;
            if(tangents.Length!=map.Length)return;
            var targets=new int[map.Length];
            var points=new List<Vector3>();
            var axes=new List<Vector3>();
            var tints=new List<Color32>();
            var flutter=new List<Vector2>();
            var blades=new List<Vector4>();
            var center=new int[Sections+1];
            var edge=new int[Sections+1];
            int fronds=0;

            // The merged guides are already bent. The final shader still
            // applies exactly the same wind phase, attachment and tip flex.
            int Add(Vector3 p,Vector3 n,Color tint,float phase,float t,float u)
            {
                points.Add(p);
                axes.Add(n);
                tints.Add(tint);
                flutter.Add(new Vector2(t,phase));
                blades.Add(new Vector4(u,0,0,0));
                return points.Count-1;
            }

            for(int start=0;start<map.Length;)
            {
                int first=start+SpineSize;
                if(first>map.Length || uv[start].z!=0 || form[first-1].x!=1)return;
                int next=first;
                while(next<map.Length && uv[next].z>0)
                {
                    if(next+BladeSize>map.Length || uv[next].x!=0 || uv[next].y!=-1 ||
                       uv[next+BladeSize-1].y!=1)return;
                    next+=BladeSize;
                }
                int count=(next-first)/BladeSize;
                if(count<2*Sections+1 || count%2!=1)return;
                int pairs=count/2;
                float phase=form[start].y;
                fronds++;
                for(int k=0;k<=Sections;k++)
                {
                    int row=start+k*6;
                    var spine=(positions[row]+positions[row+2])*.5f;
                    if(k==Sections)
                    {
                        // Carry the terminal blade beyond the last station.
                        // Both wings end on this vertex, even in a gust.
                        int tip=next-BladeSize;
                        float u=uv[tip+10].x;
                        spine+=spans[tip]*u-Vector3.up*(uv[tip].w*u*u);
                    }
                    var along=positions[Mathf.Min(row+6,first-3)]-positions[Mathf.Max(row-6,start)];
                    var side=positions[row]-positions[row+2];
                    center[k]=Add(spine,Vector3.Cross(along,side).normalized,
                        (Color)colors[row+2]*.86f,phase,form[row].x,0);
                }
                // The old rachis flattens into the same centreline that both
                // halves share. No buried geometry survives the re-index.
                for(int j=0;j<SpineSize;j++)targets[start+j]=center[j/6];

                for(int wing=0;wing<2;wing++)
                {
                    int run=first+wing*pairs*BladeSize;
                    edge[Sections]=center[Sections];
                    for(int k=0;k<Sections;k++)
                    {
                        int leaf=run+Mathf.Clamp(Mathf.RoundToInt(k*(float)pairs/Sections-.5f),0,pairs-1)*BladeSize;
                        float u=uv[leaf+10].x;
                        Vector3 axis=spans[leaf],across=tangents[leaf];
                        var reach=axis*u-Vector3.up*(uv[leaf].w*u*u);
                        var n=Vector3.Cross(axis-Vector3.up*(2*uv[leaf].w*u),across).normalized;
                        // Taper the base and allow for the missing outer
                        // half-width of each leaflet at the silhouette.
                        float width=k==0?.34f:1.02f;
                        edge[k]=Add(points[center[k]]+reach*width,n,
                            (Color)colors[leaf]*(.81f+.19f*u),phase,k/(float)Sections,k==0?0:u);
                    }
                    for(int b=0;b<pairs;b++)
                    {
                        int leaf=run+b*BladeSize;
                        // Across reverses on the opposite side of the rachis.
                        int row=start+3*Mathf.Min(11,(int)(form[leaf].x*12));
                        bool forward=Vector3.Dot(tangents[leaf],positions[row+3]-positions[row])>0;
                        for(int j=0;j<BladeSize;j++)
                        {
                            bool upper=(uv[leaf+j].y>0)==forward;
                            int k=Mathf.RoundToInt((b+(upper?1:0))*(float)Sections/pairs);
                            targets[leaf+j]=j<6?center[k]:edge[k];
                        }
                    }
                }
                for(int i=next-BladeSize;i<next;i++)targets[i]=center[Sections];
                start=next;
            }

            var triangles=new List<int>();
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=targets[map[indices[i]]],b=targets[map[indices[i+1]]],c=targets[map[indices[i+2]]];
                if(a==b || a==c || b==c)continue;
                triangles.Add(a);triangles.Add(b);triangles.Add(c);
            }
            // Two quads per station, except the two triangles at the tip.
            if(triangles.Count!=fronds*(4*Sections-2)*3)return;

            var endPosition=new List<Vector4>(distant.vertexCount);
            var endNormal=new List<Vector4>(distant.vertexCount);
            var endTint=new List<Vector4>(distant.vertexCount);
            for(int i=0;i<map.Length;i++)
            {
                if(map[i]!=i)continue;
                int j=targets[i];
                var p=points[j];var n=axes[j];
                endPosition.Add(new Vector4(p.x,p.y,p.z,blades[j].x));
                endNormal.Add(new Vector4(n.x,n.y,n.z,flutter[j].x));
                endTint.Add((Color)tints[j]);
            }
            joining=UnityEngine.Object.Instantiate(distant);
            joining.name=source.name+" (joining)";
            joining.SetUVs(4,endPosition);
            joining.SetUVs(5,endNormal);
            joining.SetUVs(6,endTint);
            // Positive span selects the second, post-bend fold.
            var pivot=source.bounds.center;
            var bounds=new Vector4[distant.vertexCount];
            System.Array.Fill(bounds,new Vector4(pivot.x,pivot.y,pivot.z,span));
            joining.SetUVs(7,bounds);
            joining.bounds=source.bounds;

            ribbons=new Mesh{name=source.name+" (whole fronds)"};
            ribbons.SetVertices(points);
            ribbons.SetNormals(axes);
            ribbons.SetColors(tints);
            ribbons.SetUVs(0,blades);
            ribbons.SetUVs(2,flutter);
            ribbons.SetTriangles(triangles,0,false);
            ribbons.bounds=source.bounds;
        }
    }
}
