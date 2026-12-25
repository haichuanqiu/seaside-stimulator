using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed partial class GardenFoldMesh
    {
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
