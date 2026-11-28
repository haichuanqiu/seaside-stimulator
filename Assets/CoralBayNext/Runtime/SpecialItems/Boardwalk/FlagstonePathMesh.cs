using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBayNext.Presentation
{
    internal static class FlagstonePathMesh
    {
        // Lay out the stones in metres along/across the ribbon before bending them onto the island.
        internal static Mesh Build(BoardwalkNode path, List<Vector3> knots, PathAnchorResolver resolver, Transform environment, out Vector2[] edges)
        {
            var arc = new BoardwalkArcTable(knots);
            float width = path.width, length = Mathf.Max(.01f, arc.Length);
            int columns = Mathf.Max(2, Mathf.RoundToInt(width / .46f));
            int rows = Mathf.Clamp(Mathf.RoundToInt(length / .4f), 1, 1600);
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
            Vector3 Surface(Vector2 p,float rise)
            {
                float t = arc.Parameter(p.y);
                var center = BezierPath.Evaluate(knots,t);
                var tangent = BezierPath.Evaluate(knots,Mathf.Min(1,t+.001f))-BezierPath.Evaluate(knots,Mathf.Max(0,t-.001f));
                var right = Vector3.Cross(Vector3.up,tangent).normalized;
                // A wandering verge breaks the straight cut along the outermost stones.
                float verge = (Mathf.PerlinNoise(p.y*1.7f,p.x/width+7f)-.5f)*.13f;
                var local = center+right*(p.x-width*.5f+verge*Mathf.Abs(2*p.x/width-1));
                return resolver.GroundSurface(path,local,environment)+Vector3.up*rise;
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
                if (col==0 || row==0) continue;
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
                for (int y=Mathf.Max(0,row-2);y<=Mathf.Min(rows-1,row+2);y++)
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
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }
}