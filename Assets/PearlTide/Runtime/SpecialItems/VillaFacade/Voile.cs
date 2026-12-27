using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PearlTide.Presentation
{
    // Same topology when drawn and tied, including the sash. The two halves
    // never share vertices at the centre of the rail.
    public static class Voile
    {
        public static void Sew(Mesh mesh,float width,float drop,int mode,Vector3 origin)
        {
            const int nx=56,ny=48;
            var vertices=new List<Vector3>();
            var colors=new List<Color32>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            void Add(Vector3 point,float u,float v,int i,int j,int stride,int sign)
            {
                int k=vertices.Count;
                vertices.Add(origin+point);
                colors.Add(new Color32(255,255,255,255));
                uv.Add(new Vector2(u,1-v));
                if(i==0||j==0)return;
                int a=k-stride-1,b=k-stride,c=k-1;
                indices.Add(a);indices.Add(sign>0?b:c);indices.Add(k);
                indices.Add(a);indices.Add(k);indices.Add(sign>0?c:b);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                const float waist=.5f;
                float W=width*.5f;
                for(int j=0;j<=ny;j++)
                for(int i=0;i<=nx;i++)
                {
                    float u=i/(float)nx,v=j/(float)ny;
                    float t=Clamp01(v/waist);
                    float flare=Clamp01((v-waist)/(1-waist));
                    bool tied=mode==2;
                    // A quarter ellipse runs from the rail to the tie. The
                    // inner edge drops almost vertically before sweeping out.
                    float arc=Sqrt(Max(0,1-t*t));
                    float span=mode==1?.135f:mode==3?1:.056f+.915f*arc+.19f*Pow(flare,1.36f);
                    float bow=Sin(PI*t);
                    float fold=Sin(u*PI*12+.48f*Sin(v*6)+.64f*flare*u);
                    float x=W*(1-u*span)-.012f;
                    if(tied)x+=.047f*bow*(1-u)+.039f*flare;
                    float y=-v*drop-.012f*Sin(PI*u)-.048f*bow*u;
                    float z=fold*(.013f+.05f*Sqrt(span))+.04f*flare+
                        .041f*Sin(PI*v)+(tied?(.21f*bow+.107f*Sin(flare*PI))*(.45f+.55f*u):0);
                    Add(new Vector3(sign*x,y,z),u,v,i,j,nx+1,sign);
                }
                for(int j=0;j<=1;j++)
                for(int i=0;i<=16;i++)
                {
                    float a=2*PI*i/16;
                    float size=mode==2?1:.0001f;
                    Add(new Vector3(sign*(W*(1-.026f)+size*(.043f+.035f*W)*Cos(a)),
                        -drop*waist+size*(j-.5f)*.09f,.041f+size*.067f*Sin(a)),i/16f,j,i,j,17,sign);
                }
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);
            mesh.subMeshCount=1;mesh.SetTriangles(indices,0);mesh.RecalculateNormals();
            var normals=mesh.normals;
            for(int i=0;i<normals.Length;i++)
            {
                // Soften the self-shadow across the pleats.
                var normal=normals[i];
                normals[i]=(Vector3.forward+.48f*normal+Vector3.up*.51f).normalized;
            }
            mesh.normals=normals;
            mesh.RecalculateBounds();
        }
    }
}
