using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    internal static class FlagstonePathMesh
    {
        // Lay out the stones in metres along/across the ribbon before bending them onto the island.
        internal static Mesh Build(BoardwalkNode path, List<Vector3> knots, PathAnchorResolver resolver, Transform environment, out Vector2[] edges,bool slabs=false)
        {
            var arc = new BoardwalkArcTable(knots);
            float width = path.width, length = Mathf.Max(.01f, arc.Length);
            int columns = slabs?1:Mathf.Max(2, Mathf.RoundToInt(width / .46f));
            int rows = Mathf.Clamp(Mathf.RoundToInt(length / (slabs?.91f:.4f)), 1, 1600);
            float dx = width / columns, dz = length / rows;
            int seed = 61;
            foreach (char c in path.id) seed = unchecked(seed * 31 + c);
            var random = new System.Random(seed);
            float Noise() => (float)random.NextDouble();
            var sites = new Vector2[columns,rows];
            for (int row=0;row<rows;row++)
                for (int col=0;col<columns;col++)
                    sites[col,row] = new Vector2((col+.15f+.7f*Noise())*dx,(row+.15f+.7f*Noise())*dz);

            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            Vector3 Surface(Vector2 p,float rise,bool support=false)
            {
                float t = arc.Parameter(p.y);
                var center = BezierPath.Evaluate(knots,t);
                var tangent = BezierPath.Evaluate(knots,Mathf.Min(1,t+.001f))-BezierPath.Evaluate(knots,Mathf.Max(0,t-.001f));
                var right = Vector3.Cross(Vector3.up,tangent).normalized;
                // A wandering verge breaks the straight cut along the outermost stones.
                float verge = slabs?0:(Mathf.PerlinNoise(p.y*1.7f,p.x/width+7f)-.5f)*.13f;
                var local = center+right*(p.x-width*.5f+verge*Mathf.Abs(2*p.x/width-1));
                var surface = support ? resolver.GroundSurface(path,local,environment,false)
                    : resolver.DeckSurface(path,local,environment,knots,t);
                return surface+Vector3.up*rise;
            }
            int Vertex(Vector2 p,float rise,Color tint)
            {
                colors.Add(tint);
                vertices.Add(Surface(p,rise));
                return vertices.Count-1;
            }
            void Face(int a,int b,int c) { triangles.Add(a);triangles.Add(b);triangles.Add(c); }

            // Continuous earth under the joints also makes the whole ribbon selectable and walkable.
            edges = new Vector2[(rows+1)*2];
            var earth = new Color(.21f,.165f,.12f);
            for (int row=0;row<=rows;row++)
            for (int col=0;col<=columns;col++)
            {
                int a = Vertex(new Vector2(col*dx,row*dz),.015f,earth);
                if (col==0 || col==columns)
                {
                    var world = path.transform.position + Quaternion.Euler(0,path.transform.yaw,0)*(vertices[a]*path.transform.scale);
                    edges[2*row+(col==0 ? 0 : 1)] = new Vector2(world.x,world.z);
                }
                if (slabs || col==0 || row==0) continue;
                int b=a-columns-1;
                Face(b-1,a-1,a); Face(b-1,a,b);
            }

            var polygon = new List<Vector2>(12);
            var scratch = new List<Vector2>(12);
            for (int row=0;row<rows;row++)
            for (int col=0;col<columns;col++)
            {
                var site=sites[col,row];
                polygon.Clear();
                float x0=Mathf.Max(0,(col-2)*dx), x1=Mathf.Min(width,(col+3)*dx);
                float z0=Mathf.Max(0,(row-2)*dz), z1=Mathf.Min(length,(row+3)*dz);
                polygon.Add(new Vector2(x0,z0)); polygon.Add(new Vector2(x1,z0));
                polygon.Add(new Vector2(x1,z1)); polygon.Add(new Vector2(x0,z1));
                if(!slabs)for (int y=Mathf.Max(0,row-2);y<=Mathf.Min(rows-1,row+2);y++)
                for (int x=Mathf.Max(0,col-2);x<=Mathf.Min(columns-1,col+2);x++)
                {
                    if (x==col && y==row) continue;
                    var normal=sites[x,y]-site;
                    float limit=normal.sqrMagnitude*.5f;
                    scratch.Clear();
                    var prev=polygon[polygon.Count-1];
                    float before=Vector2.Dot(prev-site,normal)-limit;
                    foreach (var next in polygon)
                    {
                        float after=Vector2.Dot(next-site,normal)-limit;
                        if ((before<0)!=(after<0)) scratch.Add(Vector2.Lerp(prev,next,before/(before-after)));
                        if (after<=0) scratch.Add(next);
                        prev=next;before=after;
                    }
                    (polygon,scratch)=(scratch,polygon);
                }
                if(slabs)
                {
                    // Shared cross sections fan around a bend. Keep the shoulder and
                    // the adjacent slab separated on both sides of the centre line.
                    site=new Vector2(dx*(.45f+.1f*Noise()),(row+.5f)*dz);
                    polygon.Clear();
                    var half=new Vector2(dx*(.408f+.062f*Noise()),dz*.5f);
                    float inset=Mathf.Min(.075f,dz*.095f);
                    for(int j=0;j<4;j++)
                    {
                        var sign=new Vector2(j==0 || j==3?-1:1,j<2?-1:1);
                        float radius=Mathf.Min(.24f,Mathf.Min(dx,dz)*(.15f+.11f*Noise()));
                        float taper=(Noise()-.5f)*dx*.116f;
                        var corner=site+Vector2.Scale(sign,new Vector2(half.x+taper,half.y-inset-.022f*Noise())-Vector2.one*radius);
                        for(int k=0;k<=5;k++)
                        {
                            float angle=(j+2+k*.2f)*Mathf.PI*.5f;
                            polygon.Add(corner+radius*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)));
                        }
                    }
                    var limestone=Color.Lerp(new Color(.455f,.425f,.31f),new Color(.82f,.78f,.62f),Noise());
                    // The plinth is a scaled copy of this tread, including the
                    // tapered corners on bends. Each foot samples the seabed.
                    int baseRing=vertices.Count;
                    foreach(var pt in polygon)
                    {
                        var core=Vector2.Lerp(site,pt,.77f);
                        vertices.Add(Surface(core,-.105f,true));
                        colors.Add(new Color(.093f,.128f,.104f));
                        Vertex(core,-.031f,new Color(.19f,.217f,.135f));
                        Vertex(pt,-.055f,limestone*.45f);
                    }
                    for(int j=0;j<polygon.Count;j++)
                    {
                        int a=baseRing+j*3,b=baseRing+(j+1)%polygon.Count*3;
                        for(int k=0;k<2;k++){Face(a+k,b+k+1,b+k);Face(a+k,a+k+1,b+k+1);}
                    }
                    int top=Vertex(site,BoardwalkDefinition.SlabTop,limestone);
                    int first=vertices.Count;
                    foreach(var pt in polygon)
                    {
                        var edge=Vector2.MoveTowards(pt,site,.017f);
                        Vertex(pt,-.055f,new Color(.145f,.16f,.066f));
                        Vertex(pt,.153f,limestone*.75f);
                        Vertex(edge,BoardwalkDefinition.SlabTop-.001f,limestone);
                        Vertex(edge,BoardwalkDefinition.SlabTop-.001f,limestone);
                    }
                    for(int j=0;j<polygon.Count;j++)
                    {
                        int a=first+j*4,b=first+(j+1)%polygon.Count*4;
                        Face(top,b+3,a+3);
                        for(int k=0;k<2;k++){Face(a+k,b+k+1,b+k);Face(a+k,a+k+1,b+k+1);}
                    }
                    continue;
                }
                var tint=Color.Lerp(new Color(.32f,.305f,.29f),new Color(.61f,.54f,.46f),Noise());
                float height=.039f+.016f*Noise();
                int center=Vertex(site,height+.004f,tint);
                int ring=vertices.Count;
                foreach(var corner in polygon)
                {
                    Vertex(Vector2.Lerp(corner,site,.075f),.017f,tint*.78f);
                    Vertex(Vector2.Lerp(corner,site,.14f),height,tint);
                }
                for(int j=0;j<polygon.Count;j++)
                {
                    int a=ring+j*2,b=ring+((j+1)%polygon.Count)*2;
                    Face(center,b+1,a+1); Face(a,b+1,b); Face(a,a+1,b+1);
                }
            }
            var mesh=new Mesh { name="Island flagstones",indexFormat=IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(triangles,0);
            if(slabs)
            {
                var uv=new List<Vector2>(vertices.Count);
                foreach(var p in vertices)uv.Add(new Vector2(p.x+p.y*.54f,p.z+p.y)*1.65f);
                mesh.SetUVs(0,uv);
            }
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}