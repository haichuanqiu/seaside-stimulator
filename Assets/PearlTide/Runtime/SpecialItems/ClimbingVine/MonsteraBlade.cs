using UnityEngine;
using static UnityEngine.Mathf;
using Facet=PearlTide.Presentation.VineGeometry.Facet;

namespace PearlTide.Presentation
{
    // One climbing node, one geniculate petiole and a single cordate blade.
    // Stations follow the primary veins, from the basal ear to the drip tip.
    internal static class MonsteraBlade
    {
        static readonly Vector2[] margin={
            new(.012f,-.12f),new(.169f,-.247f),new(.368f,-.18f),
            new(.493f,.007f),new(.517f,.255f),new(.468f,.474f),
            new(.371f,.652f),new(.237f,.799f),new(.122f,.888f),new(0,1)
        };
        static readonly float[] origin={0,.014f,.048f,.11f,.199f,.314f,.446f,.582f,.741f,1};
        static readonly float[] fractions={0,.016f,.112f,.154f,.26f,.304f,.525f,.586f,.81f,1};
        static Color32 Ink(int rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        internal static void Grow(VineGeometry mesh,Vector3 root,Vector3 n,float r,float phase,bool simplified=false,float maturity=1f)
        {
            var up=Vector3.up;
            var side=Vector3.Cross(Abs(n.y)>.94f?Vector3.forward:up,n).normalized;
            var normal=(n+side*(.46f*Sin(phase))+up*(.24f+.2f*Cos(phase))).normalized;
            var down=Vector3.ProjectOnPlane(Abs(normal.y)>.95f?Vector3.back:-up,normal).normalized;
            down=Quaternion.AngleAxis(35*Sin(phase*1.75f),normal)*down;
            side=Vector3.Cross(normal,down);
            float age=maturity*InverseLerp(.065f,.203f,r)*(.82f+.18f*mesh.Unit());
            float length=r*(1.05f+.19f*age);
            var foot=root-n*r;
            var joint=root-length*(down*.31f+normal*.075f);
            var elbow=Vector3.Lerp(foot,joint,.77f)-down*(.095f*length);
            mesh.Reed(foot,elbow,.027f*length,.017f*length,Ink(0x497324),Ink(0x87a941));
            mesh.Reed(elbow,joint,.017f*length,.021f*length,Ink(0x87a941),Ink(0xa3be62));
            var green=Color32.Lerp(Ink(0x98c74d),Ink(0x1a693e),age*.8f+.2f*mesh.Unit());
            var vein=Color32.Lerp(Ink(0xcfe179),Ink(0x81ac56),age);
            // Share the exact midrib and the wind weights between both halves.
            for(int sign=-1;sign<=1;sign+=2)
            {
                var edge=side*sign;
                float skew=.94f+.11f*mesh.Unit();
                var face=new Facet(joint-down*(length*.15f),joint+edge*(length*.747f)+down*(length*.086f),
                    joint+down*length-normal*(.195f*length),normal,green,1);
                mesh.Patch(face);
                int subdivisions=simplified || age<.22f?3:8;
                int cols=subdivisions==3?4:9;
                int rows=9*subdivisions;
                for(int k=0;k<9;k++)
                {
                    float rhythm=Sin(phase*4+k*8.7f+sign);
                    float drift=.084f*rhythm;
                    bool hole=age>.47f && k>=(sign==1?2:1) && k<7 && age+.16f*Sin(phase+k*8+sign)>.59f;
                    bool split=k>=2 && k<8 && age>.26f+.067f*Abs(k-4)+.089f*Cos(phase+k*5+sign);
                    float opening=Clamp01((age-.24f)*1.75f);
                    for(int station=k==0?0:1;station<=subdivisions;station++)
                    for(int i=0;i<=cols;i++)
                    {
                        int row=k*subdivisions+station;
                        int j=subdivisions==8?station-1:station;
                        float f=station/(float)subdivisions;
                        float u=cols==4?i==0?0:i==1?.018f:(i-1)/3f:fractions[i];
                        float v=f;
                        if(subdivisions==8)
                        {
                            if(station==1 || station==7)v=station==1?.057f:.943f;
                            if(j==1 || j==5)
                            {
                                v=j==1?.197f:.803f;
                                if(split && i>=8)
                                {
                                    v+=drift*.68f;
                                    if(i==9)u-=.014f*(1+rhythm*.6f);
                                }
                            }
                        }
                        bool cut=false;
                        if(j>=2 && j<=4 && subdivisions==8)
                        {
                            // Ovoid enclosed holes and a separate, open-ended cleft.
                            // For each cut, bow the two lips apart around a rounded inner end.
                            if(hole && i>=2 && i<=5)
                            {
                                cut=(j==3||j==4)&&i>=3;
                                float breadth=(i==2||i==5?.078f:.149f)*opening*(.83f+.15f*rhythm);
                                v=.5f+drift+(j-3)*breadth;
                                if(j==3)u+=i==2?-.013f:i==5?.018f:0;
                                u=.188f+(u-.188f)*(.85f-.22f*rhythm)+.033f*Cos(4*k+sign);
                            }
                            if(split && i>=6)
                            {
                                cut=(j==3||j==4)&&i>=7;
                                float lip=(i==6?.026f:i==7?.076f:i==8?.102f:.169f)*(.85f+.24f*rhythm);
                                v=.5f+drift+lip*(j-3)*opening;
                                if(i==6||i==7)u+=.101f*rhythm+(hole?.008f:-.075f)+.042f*(1-opening)-(j==3&&i==6?.034f:0);
                                if(i==9)u-=j==3?.135f:.081f+.03f*rhythm;
                                if(i==8)v+=.015f*(j-3)*opening;
                            }
                        }
                        // A curved fan from midrib to margin. Neither half is a
                        // mirrored rectangular grid with notches punched in it.
                        float s=(k+v)/9;
                        float mid=Lerp(origin[k],origin[k+1],v)+sign*.027f*Sin(s*PI);
                        var a=margin[k];var b=margin[k+1];
                        var c=margin[Max(0,k-1)];var d=margin[Min(9,k+2)];
                        var outer=Vector2.Lerp(a,b,v)+.5f*v*(1-v)*((2*a-b-c)*(1-v)+(2*b-a-d)*v);
                        outer.y+=sign*.032f*Sin(s*PI)+.011f*Sin(7*s+phase+sign)*Sin(s*PI);
                        float bulge=Sin(PI*v);
                        outer.x+=.005f*bulge+.029f*Sin(PI*s)*Sin(phase+sign+5*s);
                        float across=outer.x*u*skew;
                        float along=Lerp(mid,outer.y,u)+.063f*u*(1-u)*Sin(s*PI);
                        across+=.057f*u*(1-u)*Cos(PI*s)*(1-s);
                        float ripple=Sin(phase+6*s+sign);
                        float arch=.127f*Sin(PI*mid)-.19f*mid*mid-.43f*across*across
                            +.046f*ripple*u*u*Sin(PI*s)+.022f*bulge*u*Sin(PI*s)+.018f*Sin(13*s+phase+sign)*u*Sin(PI*s);
                        float ridge=i==0?.008f*(1-mid):0;
                        var p=joint+length*(down*along+edge*across+normal*(arch+ridge));
                        var lit=(normal+down*(.38f*mid-.46f*Cos(PI*mid))+
                            edge*(.78f*across-.16f*ripple*u+.235f*Cos(PI*v)*u+.12f*Sin(12*s+phase*2)*u)).normalized;
                        var pigment=Color32.Lerp(green,Ink(0x529242),.16f+.15f*bulge+.115f*ripple*u);
                        if(i==0)pigment=vein;
                        else if(station==0||station==subdivisions)pigment=Color32.Lerp(pigment,vein,(cols==4?.23f:.71f)*(1-u));
                        mesh.Lamina(face,i,cols,row,rows,p,lit,pigment,r*.036f*(.28f+.72f*mid),
                            u,mid,cut);
                    }
                }
            }
        }
    }
}
