using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace PearlTide.Editor
{
    internal sealed class FurnitureMesh
    {
        static readonly Vector3 Up=Vector3.up;
        internal static Vector3 Radial(float a)=>new(Sin(a),0,Cos(a));
        static Color32 Paint(int rgb)
        {
            Color c=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            return QualitySettings.activeColorSpace==ColorSpace.Linear ? c.linear : c;
        }
        readonly List<Vector3> positions=new();
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();

        public void Grid(int columns,int rows,Func<float,float,Vector3> pos,
            Func<float,float,int> pigment,bool reverse=false,bool closed=false)
        {
            int first=positions.Count;
            int stride=closed?columns:columns+1;
            for(int j=0;j<=rows;j++)
            for(int i=0;i<stride;i++)
            {
                float u=(float)i/columns,v=(float)j/rows;
                positions.Add(pos(u,v));
                colors.Add(Paint(pigment(u,v)));
            }
            for(int j=0;j<rows;j++)
            for(int i=0;i<columns;i++)
            {
                int a=first+j*stride+i,b=first+j*stride+(i+1)%stride;
                if(reverse)(a,b)=(b,a);
                Tri(a,b,b+stride);Tri(a,b+stride,a+stride);
            }
        }
        void Tri(int a,int b,int c)
        {
            if((positions[a]-positions[b]).sqrMagnitude<1e-12f ||
               (positions[b]-positions[c]).sqrMagnitude<1e-12f ||
               (positions[a]-positions[c]).sqrMagnitude<1e-12f)return;
            indices.Add(a);indices.Add(b);indices.Add(c);
        }
        public void Lathe(int sides,params (float r,float y,int tint)[] profile)
        {
            int rows=profile.Length-1;
            Grid(sides,rows,(u,v)=>{
                var p=profile[RoundToInt(v*rows)];
                return Radial(2*PI*u)*p.r+Up*p.y;
            },(u,v)=>profile[RoundToInt(v*rows)].tint,closed:true);
        }
        public void Rod(Vector3 a,Vector3 b,float r,float end,int tint,int sides=6)
        {
            var dir=(b-a).normalized;
            var x=Vector3.Cross(dir,Abs(dir.y)>.92f?Vector3.forward:Up).normalized;
            var z=Vector3.Cross(x,dir);
            Grid(sides,1,(u,v)=>Vector3.Lerp(a,b,v)+Lerp(r,end,v)*
                (x*Sin(2*PI*u)+z*Cos(2*PI*u)),(u,v)=>tint,closed:true);
        }
        public Mesh Finish()
        {
            var m=new Mesh();
            m.SetVertices(positions);m.SetColors(colors);m.SetTriangles(indices,0);
            m.RecalculateNormals();
            return m;
        }
        // Profiles run from the underside to the crown. A narrow contrasting
        // welt is part of the same surface, so there are no overlapping decals.
        public void Pad(Vector3 center,Vector3 size,float corner,int color,
            Quaternion rotation=default,int welt=0,float crown=0)
        {
            if(rotation==default)rotation=Quaternion.identity;
            float h=size.y*.5f;
            float bevel=Min(corner*.8f,h*(crown>0?.91f:.43f));
            var rings=new List<(float inset,float y,int dye)>{
                (Min(size.x,size.z)*.5f,-h,color),
                (bevel,-h,color),(.28f*bevel,-h+.25f*bevel,color),(0,-h+bevel,color)};
            if(welt!=0)
            {
                float y=crown>0?0:h*.36f;
                float r=Min(.0055f,(h-bevel)*.85f);
                rings.Add((0,y-r,color));
                rings.Add((-r,y-r*.78f,welt));
                rings.Add((-r,y+r*.78f,welt));
                rings.Add((0,y+r,color));
            }
            rings.Add((0,h-bevel,color));
            rings.Add((.28f*bevel,h-.25f*bevel,color));
            rings.Add((bevel,h,color));
            if(crown>0)rings.Add((Min(size.x,size.z)*.18f,h+crown*.79f,color));
            rings.Add((Min(size.x,size.z)*.5f,h+crown,color));
            int n=crown>0?6:corner<.026f?2:4;
            Grid(4*n,rings.Count-1,(u,v)=>{
                int i=RoundToInt(u*4*n),j=RoundToInt(v*(rings.Count-1));
                var (inset,y,_)=rings[j];
                if(j==0 || j==rings.Count-1)return center+rotation*(Up*y);
                int side=i/n;
                float angle=(side+(i%n)/(n-1f))*(PI*.5f);
                float radius=Max(.001f,corner-inset);
                var p=new Vector3((size.x*.5f-inset-radius)*(side<2?1:-1),y,
                    (size.z*.5f-inset-radius)*(side==0||side==3?1:-1));
                return center+rotation*(p+Radial(angle)*radius);
            },(u,v)=>rings[RoundToInt(v*(rings.Count-1))].dye,closed:true);
        }

        // Rounded linen pillows use a continuous crown and a pinched seam.
        public void Pillow(Vector3 center,Vector3 size,int dye,Quaternion tilt,int edge)
        {
            float[] levels={-1,-.95f,-.84f,-.68f,-.48f,-.25f,-.06f,-.037f,.037f,.06f,.25f,.48f,.68f,.84f,.95f,1};
            float RoundPower(float x)=>Abs(x)<1e-5f?0:Sign(x)*Pow(Abs(x),.47f);
            Grid(28,levels.Length-1,(u,v)=>{
                float h=levels[RoundToInt(v*(levels.Length-1))];
                float k=Pow(1-h*h,.39f)*(Abs(h)<.04f?1.027f:1);
                float x=RoundPower(Sin(u*2*PI)),z=RoundPower(Cos(u*2*PI));
                var p=new Vector3(x*k,h*(1-.09f*Abs(x*z)),z*k);
                return center+tilt*Vector3.Scale(p,size)*.5f;
            },(u,v)=>Abs(levels[RoundToInt(v*(levels.Length-1))])<.04f?edge:dye,closed:true);
        }

        public void Rail(Vector3 a,Vector3 b,float width,float depth,int color)
        {
            var q=Quaternion.FromToRotation(Up,(b-a).normalized);
            Pad((a+b)*.5f,new(width,(b-a).magnitude,depth),Min(width,depth)*.16f,color,q);
        }

        internal static Mesh Save(Mesh m,string dir,string name)
        {
            var path=dir+name+".asset";
            m.name=name;
            MeshUtility.SetMeshCompression(m,ModelImporterMeshCompression.Medium);
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!old){AssetDatabase.CreateAsset(m,path);return m;}
            // Update live scene instances and preview buffers as well as the serialized asset.
            var uv=new List<Vector4>();
            m.GetUVs(0,uv);
            old.Clear(false);
            old.vertices=m.vertices;
            old.normals=m.normals;
            old.colors32=m.colors32;
            if(uv.Count!=0)old.SetUVs(0,uv);
            old.triangles=m.triangles;
            old.UploadMeshData(false);
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(m);
            return old;
        }
    }
}
