using UnityEngine;
using static UnityEngine.Mathf;
using System.Collections.Generic;

namespace Tidelight.Editor
{
    // Editor-only field union. Branches share one skin, including at forks.
    sealed class BranchSkin
    {
        readonly int n;
        readonly float step;
        readonly float[] distance,light;
        readonly Vector3 origin=new(-1.28f,-.4f,-1.28f);
        int Id(int x,int y,int z)=>x+n*(y+n*z);
        public BranchSkin(int resolution)
        {
            n=resolution;
            step=2.56f/n;
            distance=new float[n*n*n];
            light=new float[distance.Length];
            System.Array.Fill(distance,1f);
        }

        public void Limb(Vector3 a,Vector3 b,float root,float tip,float width,float edge)
        {
            var d=b-a;
            var axis=d.normalized;
            var broad=Vector3.Cross(axis,Abs(axis.z)>.91f?Vector3.up:Vector3.forward).normalized;
            float inv=1/Max(.000001f,d.sqrMagnitude);
            float pad=Max(root,tip)*width+step*2;
            var lo=Vector3Int.Max(Vector3Int.one,Vector3Int.FloorToInt((Vector3.Min(a,b)-origin-Vector3.one*pad)/step));
            var hi=Vector3Int.Min(Vector3Int.one*(n-2),Vector3Int.CeilToInt((Vector3.Max(a,b)-origin+Vector3.one*pad)/step));
            float smoothing=Min(.033f,tip*.76f);
            for(int z=lo.z;z<=hi.z;z++)
            for(int y=lo.y;y<=hi.y;y++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                int id=Id(x,y,z);
                var q=origin+new Vector3(x,y,z)*step-a;
                float t=Clamp01(Vector3.Dot(q,d)*inv);
                var delta=q-t*d;
                delta+=broad*(Vector3.Dot(delta,broad)*(1/width-1));
                float sd=delta.magnitude-Max(step*.69f,Lerp(root,tip,t));
                float blend=Clamp01(.5f+.5f*(distance[id]-sd)/smoothing);
                distance[id]=Lerp(distance[id],sd,blend)-smoothing*blend*(1-blend);
                light[id]=Lerp(light[id],edge*(Fringe?.63f+.37f*Pow(t,4):Pow(t,6)),blend);
            }
        }

        // Erode only the old limestone, before the younger colonies are added.
        public bool Fringe {get;set;}
        public void Weather()
        {
            for(int z=1;z<n-1;z++)
            for(int y=1;y<n-1;y++)
            for(int x=1;x<n-1;x++)
            {
                int i=Id(x,y,z);
                if(Abs(distance[i])>.055f)continue;
                var p=origin+step*new Vector3(x,y,z);
                float crags=Sin(20*p.x+Sin(17*p.y))*Cos(24*p.z+11*p.y);
                float rough=Sin(69*p.x+31*p.z)*Sin(61*p.y+39*p.z)*Cos(34*p.z-21*p.x);
                distance[i]+=.026f*crags+.018f*rough+.008f;
            }
        }

        // Clip only the top of the supporting rock, in the distance field
        // before polygonisation. Keep the contact patch beneath the table.
        public void UnderTable(Vector3 p,Vector3 size,float yaw)
        {
            var inv=Quaternion.Euler(0,-yaw,0);
            float span=Max(size.x,size.z)*.84f;
            var radius=new Vector3(span,.15f,span);
            var lo=Vector3Int.Max(Vector3Int.one,Vector3Int.FloorToInt((p-radius-origin)/step));
            var hi=Vector3Int.Min(Vector3Int.one*(n-2),Vector3Int.CeilToInt((p+radius-origin)/step));
            for(int z=lo.z;z<=hi.z;z++)
            for(int x=lo.x;x<=hi.x;x++)
            {
                var q=inv*(origin+new Vector3(x,0,z)*step-p);
                float r=Sqrt(q.x*q.x/(size.x*size.x)+q.z*q.z/(size.z*size.z));
                if(r>=.83f)continue;
                for(int y=lo.y;y<=hi.y;y++)
                {
                    int i=Id(x,y,z);
                    float height=origin.y+y*step-p.y;
                    float cut=Min(height-size.y*.32f+.012f,.14f-height);
                    distance[i]=Max(distance[i],Min(cut,(.83f-r)*span));
                }
            }
        }

        public void Extract(List<Vector3> v,List<Color32> tone,List<int> faces)
        {
            // One vertex per surface cell. Each crossing joins the four cells
            // around that edge, so there are no internal branch end caps.
            int[] ids=new int[distance.Length];
            int[] strides={1,n,n*n};
            int[] corner={0,1,n,n+1,n*n,n*n+1,n*n+n,n*n+n+1};
            var local=new Vector3[8];
            for(int i=0;i<8;i++)local[i]=new Vector3(i&1,(i>>1)&1,(i>>2)&1);
            for(int z=0;z<n-1;z++)
            for(int y=0;y<n-1;y++)
            for(int x=0;x<n-1;x++)
            {
                int k=Id(x,y,z),bits=0;
                for(int c=0;c<8;c++)if(distance[k+corner[c]]<0)bits|=1<<c;
                if(bits==0||bits==255)continue;
                Vector3 sum=Vector3.zero;
                float edge=0;
                int hits=0;
                for(int c=0;c<8;c++)
                for(int axis=0;axis<3;axis++)
                {
                    int other=c|(1<<axis);
                    if(c==other)continue;
                    int i=k+corner[c],j=k+corner[other];
                    if((distance[i]<0)==(distance[j]<0))continue;
                    float u=distance[i]/(distance[i]-distance[j]);
                    sum+=Vector3.Lerp(local[c],local[other],u);
                    edge+=Lerp(light[i],light[j],u);hits++;
                }
                var p=origin+step*(new Vector3(x,y,z)+sum/hits);
                ids[k]=v.Count;
                v.Add(p);
                tone.Add(new Color(edge/hits,Clamp01(.48f+.61f*p.y),.5f+.25f*Sin(p.x*7+p.z*6)));
                for(int axis=0;axis<3;axis++)
                {
                    if((distance[k]<0)==(distance[k+strides[axis]]<0))continue;
                    int b=strides[(axis+1)%3],c=strides[(axis+2)%3];
                    if(distance[k]>0)(b,c)=(c,b);
                    faces.Add(ids[k]);faces.Add(ids[k-b]);faces.Add(ids[k-b-c]);
                    faces.Add(ids[k]);faces.Add(ids[k-b-c]);faces.Add(ids[k-c]);
                }
            }
        }
    }
}
