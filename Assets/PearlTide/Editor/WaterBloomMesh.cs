using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PearlTide.Editor
{
    // Authoring only. Garden Canopy's tiles 4 and 5 are the petals of the
    // existing hibiscus and frangipani. TEXCOORD2 carries their bending frame.
    internal sealed class WaterBloomMesh
    {
        readonly List<Vector3> points=new(),normals=new(),uv=new();
        readonly List<Vector4> forms=new();
        readonly List<Color> colors=new();
        readonly List<int> indices=new();
        static readonly Vector3 up=Vector3.up;
        static Vector3 Rad(float a)=>new(Cos(a),0,Sin(a));
        static Color Tint(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        void Point(Vector3 p,Vector3 n,Color color,int i,int j,int stride,Vector3 tex=default,Vector4 form=default)
        {
            int k=points.Count;
            points.Add(p);colors.Add(color);normals.Add(n.normalized);uv.Add(tex);forms.Add(form);
            if(i==0||j==0)return;
            indices.Add(k-stride-1);indices.Add(k-1);indices.Add(k);
            indices.Add(k-stride-1);indices.Add(k);indices.Add(k-stride);
        }
        void Lily()
        {
            // An almost circular pad with a radial cleft and scalloped margin.
            for(int j=0;j<=5;j++)for(int i=0;i<=72;i++)
            {
                float t=j/5f,a=.15f+i*(2*PI-.3f)/72;
                var d=Rad(a);
                float radius=t*(.232f+.006f*Cos(16*a)+.008f*Sin(5*a));
                Point(radius*d+up*(.002f+t*t*(.016f+.006f*Cos(5*a))),up-.13f*d,
                    Color.Lerp(Tint(0x124639),Tint(0x519438),.15f+t*.68f+.13f*Cos(12*a)),i,j,73);
            }
            for(int layer=0;layer<4;layer++)
            for(int k=0;k<12-layer;k++)
            {
                var d=Rad(k*2*PI/(12-layer)+layer*2.4f);
                var side=Vector3.Cross(up,d);
                float lift=.29f+.265f*layer+.044f*Sin(k*4);
                var axis=d*Cos(lift)+up*Sin(lift);
                var normal=Vector3.Cross(axis,side);
                for(int j=0;j<=8;j++)for(int i=0;i<=4;i++)
                {
                    float t=j/8f,s=i*.5f-1;
                    float w=(.046f-.0055f*layer)*Pow(Max(.001f,Sin(PI*t)),.81f);
                    var p=up*(.022f+.007f*layer)+d*.013f+axis*((.16f-.025f*layer)*t)
                        +side*(w*s)+normal*(w*(.36f*s*s-.35f));
                    var color=Color.Lerp(Tint(0xffecd9),Tint(layer==0?0xd52276:0xff6199),Clamp01(.9f*t*t+.24f*Abs(s)));
                    Point(p,normal+up*.32f-side*(s*.57f)+axis*(.29f-.52f*t),color,i,j,5);
                }
            }
            for(int k=0;k<28;k++)
            {
                var d=Rad(2.4f*k);
                var start=up*.053f+d*(.003f+.00068f*k);
                Tube(start,start+up*(.066f-.0011f*k)+d*.014f,.0034f,.0018f,0xff9c18,0xffed4b);
            }
        }
        void Tube(Vector3 a,Vector3 b,float r0,float r1,int root,int tip)
        {
            var axis=(b-a).normalized;
            var x=Vector3.Cross(axis,Abs(axis.y)>.9f?Vector3.right:up).normalized;
            for(int j=0;j<3;j++)for(int i=0;i<=7;i++)
            {
                var d=Quaternion.AngleAxis(i*360f/7,axis)*x;
                Point(Vector3.Lerp(a,b,j*.5f)+d*(j==0?r0:j==1?r1:.0001f),d+axis*(j==2?1:.1f),
                    Tint(j==0?root:tip),i,j,8);
            }
        }
        void Plumeria()
        {
            for(int k=0;k<5;k++)
            {
                var d=Rad(2*PI*k/5+.19f);
                var side=Vector3.Cross(up,d);
                const float length=.159f;
                for(int j=0;j<=10;j++)for(int i=0;i<=8;i++)
                {
                    float u=i/8f,t=j/10f,s=2*u-1;
                    var p=d*(t*length)+side*(s*length*.46f)+up*(.014f+.004f*Sin(k*5)*t);
                    var tex=new Vector3((1.004f+u*.992f)*.25f,(1.004f+t*.992f)*.25f,2);
                    var form=new Vector4(d.x*length,0,d.z*length,1);
                    Point(p,up,Color.white,i,j,9,tex,form);
                }
            }
        }

        void Hibiscus()
        {
            // Tile 4 is the entire corolla. Lift the lobes around a single eye.
            for(int j=0;j<=26;j++)for(int i=0;i<=26;i++)
            {
                float x=i/13f-1,z=j/13f-1;
                float a=Atan2(z,x),t=Sqrt(x*x+z*z);
                float ripple=.009f*Sin(5*a)+.006f*Sin(14*a+t*6)+.003f*Cos(29*a);
                var p=new Vector3(.206f*x,.022f+.059f*Min(t*1.9f,1)-.03f*t*t+ripple*t*t,.206f*z);
                var normal=up+Rad(a)*(.47f*t-.62f)+Rad(a+PI*.5f)*.18f*Sin(5*a);
                var uv=new Vector3(.125f+.124f*x,.375f+.124f*z,2);
                Point(p,normal,Color.white,i,j,27,uv);
            }
            var tip=new Vector3(.034f,.143f,-.018f);
            Tube(up*.012f,up*.041f,.034f,.016f,0x550022,0x8d0034);
            Tube(up*.012f,tip,.009f,.005f,0x920932,0xff4249);
            for(int i=0;i<25;i++)
            {
                var a=tip-up*(.04f*i/25);
                var b=a+Rad(i*2.4f)*.02f+up*.007f;
                Tube(a,b,.0014f,.0046f,0xe95223,0xffcc24);
            }
            for(int j=0;j<5;j++)Tube(tip,tip+up*.018f+Rad(j*1.257f)*.012f,.002f,.005f,0xff6437,0xe52336);
        }
        internal Mesh Create(int variant,string key)
        {
            if(variant==0)Lily();else if(variant==1)Plumeria();else Hibiscus();
            var m=new Mesh{name=key};
            m.SetVertices(points);m.SetNormals(normals);m.SetColors(colors);m.SetTriangles(indices,0);
            m.SetUVs(0,uv);m.SetUVs(2,forms);
            // Include the shader's rolled petals in culling and flotation.
            if(variant==1)m.bounds=new Bounds(up*.061f,new Vector3(.4f,.122f,.4f));
            return m;
        }
    }
}
