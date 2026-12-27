using UnityEngine;
using static UnityEngine.Mathf;
using Facet=PearlTide.Presentation.VineGeometry.Facet;

namespace PearlTide.Presentation
{
    // Mucuna bennettii. A pendulous rachis carries short pedicels.
    // The flowers turn back UP towards the peduncle, even on a sloping support.
    internal static class ScarletRaceme
    {
        static readonly Vector3 up=Vector3.up;
        static Color32 Ink(int rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color32 Dye(int a,int b,float t)=>Color32.Lerp(Ink(a),Ink(b),t);
        internal static void Grow(VineGeometry mesh,Vector3 root,Vector3 n,float r,float phase)
        {
            var x=Vector3.Cross(up,n);
            x=x.sqrMagnitude<.001f?Vector3.right:x.normalized;
            var z=Vector3.Cross(x,up);
            var head=root+z*(.115f*r);
            var prev=root;
            int count=r>.16f?18:12;
            for(int j=0;j<count;j++)
            {
                float t=j/(count-1f);
                float azimuth=phase+j*2.4f+mesh.Unit()*.58f;
                var radial=x*Cos(azimuth)+z*Sin(azimuth);
                float scale=(.91f+.14f*mesh.Unit())*(1-.42f*t*t*t);
                var axis=head+r*(x*(.12f*Sin(3*t+phase)) - up*(.18f+1.57f*t)+z*(.13f*Sin(4*t)));
                float width=r*(.022f-.012f*t);
                mesh.Reed(prev,axis,width+.001f,width,Ink(0x61352b),Ink(0x582423));
                prev=axis;
                float size=r*.575f*scale;
                var foot=axis+size*(radial*.096f-up*.081f);
                mesh.Reed(axis,foot,size*.043f,size*.073f,Ink(0x682128),Ink(0x9c2922));
                // The russet bell-shaped calyx cups the base of the corolla.
                var throat=foot+size*(radial*.088f-up*.021f);
                mesh.Reed(foot,throat,size*.075f,size*.113f,Ink(0x782224),Ink(0xbf4924));
                float bend=.55f+.34f*mesh.Unit();
                float tint=mesh.Unit();
                var side=Vector3.Cross(radial,up);
                var face=new Facet(foot,throat+size*(radial*.88f-up*.21f),
                    throat+size*(radial*.61f+up*(.85f*bend)),side,Dye(0xec3109,0xff5709,tint),2);
                mesh.Patch(face);
                // One folded keel, two independently curled wings and a shorter standard.
                Petal(mesh,face,throat,radial,side,size,bend,tint,0);
                for(int sign=-1;sign<=1;sign+=2)
                    Petal(mesh,face,throat,radial,side,size,bend,tint,sign);
                if(size>.082f)Petal(mesh,face,throat,radial,side,size,bend,tint,2);
            }
        }

        // Sweep closed lenticular sections around a hooked centre line. The
        // equator and both lips are distinct even from directly underneath.
        static void Petal(VineGeometry mesh,Facet face,Vector3 throat,Vector3 d,Vector3 side,
            float size,float bend,float shade,int part)
        {
            bool keel=part==0,standard=part==2;
            float wing=standard?0:part;
            int cols=keel?8:standard?4:6;
            int rows=keel?12:standard?5:9;
            if(size<.081f){rows=keel?6:4;cols=keel?6:4;}
            float stretch=keel?1:standard?.48f:.79f+.055f*part+.058f*shade;
            var crimson=Dye(0xe21b09,0xf63705,shade);
            var scarlet=Dye(0xff4105,0xff6009,shade);
            for(int j=0;j<=rows;j++)
            {
                float t=1-Pow(1-j/(float)rows,1.21f);
                float angle=-.35f+t*(keel?2.51f:standard?1.81f:2.45f)+.41f*Pow(t,5);
                float c=Cos(angle),s=Sin(angle);
                float arc=Sin(PI*t);
                float bulb=Pow(Max(0,arc),.64f)*(1.2f-.48f*t);
                float roll=wing*(.042f+.094f*arc+.073f*t)+(.5f-shade)*.26f*t*t;
                var center=throat+size*(stretch*(d*(.61f*(s+.3429f))+up*(.67f*(.93937f-c)*bend))
                    +side*roll+up*(standard?.12f*t:0));
                var tangent=(d*(.61f*c)+up*(.67f*s*bend)).normalized;
                var across=Quaternion.AngleAxis(wing*(34+24*t),tangent)*side;
                var outward=Vector3.Cross(across,tangent);
                float height=keel?.144f:standard?.053f:.129f;
                float width=keel?.101f:standard?.127f:.049f;
                for(int i=0;i<=cols;i++)
                {
                    float a=2*PI*(i%cols)/cols;
                    float w=Cos(a),h=Sin(a);
                    float depth=height*h+(keel?.035f:.057f)*w*w;
                    var p=center+size*bulb*(across*(width*w)+outward*depth);
                    var normal=(across*w+outward*(h*width/height)+tangent*(.37f*(2*t-1))).normalized;
                    float rim=Pow(Abs(h),4);
                    var color=Color32.Lerp(crimson,scarlet,Clamp01(t+.24f*rim+.19f*h));
                    color=Color32.Lerp(Ink(0x891312),color,Clamp01(t*4+.13f));
                    color=Color32.Lerp(color,Ink(0xffad36),.32f*t*t+.24f*rim*t+.21f*Max(0,h)*arc);
                    mesh.Lamina(face,i,cols,j,rows,p,normal,color,size*.042f,w,t,false,
                        keel?1-Abs(i*2f/cols-1):.5f);
                }
            }
        }
    }
}
