using UnityEngine;
using static UnityEngine.Mathf;
using Facet=PearlTide.Presentation.VineGeometry.Facet;

namespace PearlTide.Presentation
{
    // Pot-space, deterministic. Never sample scene physics while building tiles.
    internal readonly struct TropicalSpray
    {
        readonly VineGeometry mesh;
        readonly Vector3 root,n,x,y;
        readonly float r,phase;
        static readonly Vector3 up=Vector3.up;
        float Rand()=>mesh.Unit();
        static Color32 Ink(int rgb)=>new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static Color32 Dye(int a,int b,float t)=>Color32.Lerp(Ink(a),Ink(b),t);
        Vector3 Rad(float a)=>x*Cos(a)+y*Sin(a);
        internal TropicalSpray(VineGeometry geometry,Vector3 center,Vector3 normal,float radius)
        {
            mesh=geometry;root=center;n=normal;r=radius;
            x=Vector3.Cross(Abs(n.y)>.92f?Vector3.forward:up,n).normalized;
            y=Vector3.Cross(n,x);
            phase=mesh.Unit()*PI*2;
        }
        internal void Grow(VineSpecies species,float bloom)
        {
            if(r<.012f)return;
            if(species==VineSpecies.Monstera)MonsteraBlade.Grow(mesh,root,n,r,phase);
            else if(species==VineSpecies.Jade)Jade(bloom);
            else Garden(bloom);
        }
        void Jade(float bloom)
        {
            var stem=(Rad(phase)+n*.22f).normalized;
            var joint=root+stem*.19f*r;
            mesh.Stem(root-n*r*.65f,joint,n,.017f*r);
            // Three oval leaflets on the same petiole.
            for(int k=-1;k<=1;k++)
            {
                var d=(Rad(phase+k*1.22f)+n*.22f-up*.09f).normalized;
                mesh.Leaf(joint,d,(n+up*.28f).normalized,r*(k==0?.89f:.71f),Dye(0x104b29,0x87b936,Rand()));
            }
            if(r<.082f || bloom<.26f || Rand()>.21f+.32f*bloom || n.y>.66f)return;
            mesh.BloomSlot(true);
            ScarletRaceme.Grow(mesh,root,n,r,phase);
            mesh.BloomSlot(false);
        }

        void Garden(float bloom)
        {
            bool orchid=r>.07f && bloom>.32f && Rand()<.36f;
            if(!orchid)
            {
                // Arching sword fern fronds, pinnae alternate across the rachis.
                int pairs=r<.09f?5:10;
                for(int f=0;f<3;f++)
                {
                    var d=Rad(phase+2.13f*f);
                    var side=Vector3.Cross(n,d);
                    var last=root;
                    for(int i=1;i<=pairs*2;i++)
                    {
                        float t=i/(pairs*2f);
                        var joint=root+r*(d*(.9f*t)+n*(.4f*Sin(2.6f*t))-up*(.32f*t*t));
                        mesh.Stem(last,joint,n,r*.009f);
                        last=joint;
                        var dir=(side*(i%2==0?-1:1)+d*(.57f+.64f*t)+n*.24f).normalized;
                        float width=.07f+.17f*Sin(PI*Pow(t,.72f));
                        mesh.Leaf(joint,dir,n,r*width,Dye(0x1d6329,0xadd742,.65f*t+.29f*Rand()));
                    }
                }
                return;
            }
            for(int k=0;k<5;k++)
                mesh.Leaf(root,(Rad(phase+3.07f*k)+n*(.16f+.11f*k)).normalized,n,r*(.86f-.059f*k),Ink(0x297348));
            var axis=x*(Sin(phase)<0?-1:1);
            var prev=root;
            mesh.BloomSlot(true);
            for(int j=0;j<=5;j++)
            {
                float t=j*.2f;
                var foot=root+r*(n*.46f+axis*(1.35f*t-.62f)+y*(.46f-.59f*t*t));
                mesh.Stem(prev,foot,n,.018f*r);
                prev=foot;
                var face=(n+axis*((j%2==0?1:-1)*.35f)+up*.18f).normalized;
                var horizontal=Vector3.Cross(y,face).normalized;
                var vertical=Vector3.Cross(face,horizontal);
                float size=r*(.276f-.102f*t*t);
                var center=foot+face*(size*.34f)+vertical*size*(j%2==0?-.6f:.6f);
                mesh.Stem(foot,center,n,.016f*r);
                // Three sepals, a pair of broad wings, then a protruding lip.
                for(int k=0;k<6;k++)
                {
                    float a=k<3?k*2.0944f:k==3?1.32f:k==4?-1.32f:PI;
                    var d=vertical*Cos(a)+horizontal*Sin(a);
                    var side=Vector3.Cross(face,d);
                    float length=size*(k==5?.5f:1);
                    var shade=Ink(k==5?0xd32b77:0xfff2f3);
                    var petal=new Facet(center-side*length*.42f,center+side*length*.42f,center+d*length,face,shade,2);
                    mesh.Patch(petal);
                    for(int row=0;row<=4;row++)for(int col=0;col<=2;col++)
                    {
                        float v=row*.25f,u=col-1;
                        float w=Pow(Max(.001f,Sin(PI*Pow(v,1.22f))),.42f)*(k<3?.355f:.63f);
                        var pt=center+length*(d*v+side*u*w+face*(k==5?.84f*v:(k<3?.006f:.15f)+.23f*u*u*w-.13f*v*v));
                        var tint=Color32.Lerp(Ink(k==5?0xffbe23:0xea8bbb),shade,Clamp01(3*v));
                        mesh.Rib(petal,col,2,row,4,pt,(face-side*.25f*u).normalized,tint,r*.036f);
                    }
                }
            }
            mesh.BloomSlot(false);
        }
    }
}
