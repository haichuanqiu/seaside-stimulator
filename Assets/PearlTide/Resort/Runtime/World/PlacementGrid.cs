using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // A grid is an editing reference frame, never a source of saved transforms.
    internal readonly struct GridFrame
    {
        public readonly Vector3 origin;
        public readonly float yaw,step;
        public Quaternion Basis=>Quaternion.Euler(0,yaw,0);
        public GridFrame(Plot host)
        {
            origin=host?.position??Vector3.zero;
            yaw=host?.yaw??0;
            step=host==null?.5f:.25f;
        }
        public Vector3 Local(Vector3 p)=>Quaternion.Inverse(Basis)*(p-origin);
        public Vector3 Snap(Vector3 position)
        {
            var p=Local(position);
            p.x=Mathf.Round(p.x/step)*step;
            p.z=Mathf.Round(p.z/step)*step;
            return origin+Basis*p;
        }
    }

    internal readonly struct Footprint
    {
        public readonly Vector3 center,half;
        public readonly float yaw;
        public Footprint(Vector3 basePoint,Vector3 size,float angle)
        {
            half=size*.5f;center=basePoint+Vector3.up*half.y;yaw=angle;
        }
        public bool Overlaps(Footprint other)
        {
            if(Mathf.Abs(center.y-other.center.y)>=half.y+other.half.y-.001f)return false;
            return HitsAxes(other)&&other.HitsAxes(this);
        }
        bool HitsAxes(Footprint b)
        {
            Vector3 d=Quaternion.Euler(0,-yaw,0)*(b.center-center);
            float delta=(yaw-b.yaw)*Mathf.Deg2Rad,c=Mathf.Abs(Mathf.Cos(delta)),s=Mathf.Abs(Mathf.Sin(delta));
            return Mathf.Abs(d.x)<half.x+c*b.half.x+s*b.half.z-.001f&&
                   Mathf.Abs(d.z)<half.z+s*b.half.x+c*b.half.z-.001f;
        }
    }

    // Project every object (including free placements) into the active frame.
    // Multiple vertical intervals and multiple owners can coexist in a cell.
    internal sealed class PlacementGrid
    {
        readonly Dictionary<Vector2Int,List<(Plot plot,float low,float high)>> cells=new();
        readonly Vector2[] a=new Vector2[12],b=new Vector2[12];
        readonly List<Vector2Int> covered=new();
        GridFrame frame;
        int revision=-1;
        static int Clip(Vector2[] src,int n,Vector2[] dst,int axis,float sign,float edge)
        {
            if(n==0)return 0;
            int k=0;
            var prev=src[n-1];
            float before=sign*(prev[axis]-edge);
            for(int i=0;i<n;i++)
            {
                Vector2 p=src[i];
                float after=sign*(p[axis]-edge);
                if((before<0)!=(after<0))dst[k++]=Vector2.LerpUnclamped(prev,p,before/(before-after));
                if(after>=0)dst[k++]=p;
                prev=p;before=after;
            }
            return k;
        }
        void Raster(Footprint box)
        {
            covered.Clear();
            var p=frame.Local(box.center)/frame.step;
            float angle=(box.yaw-frame.yaw)*Mathf.Deg2Rad;
            var u=new Vector2(Mathf.Cos(angle),-Mathf.Sin(angle))*box.half.x/frame.step;
            var v=new Vector2(-u.y,u.x)*box.half.z/box.half.x;
            var c=new Vector2(p.x,p.z);
            float w=Mathf.Abs(u.x)+Mathf.Abs(v.x),h=Mathf.Abs(u.y)+Mathf.Abs(v.y);
            for(int x=Mathf.FloorToInt(c.x-w);x<c.x+w;x++)
            for(int z=Mathf.FloorToInt(c.y-h);z<c.y+h;z++)
            {
                a[0]=c-u-v;a[1]=c+u-v;a[2]=c+u+v;a[3]=c-u+v;
                int n=Clip(a,4,b,0,1,x);
                n=Clip(b,n,a,0,-1,x+1);
                n=Clip(a,n,b,1,1,z);
                n=Clip(b,n,a,1,-1,z+1);
                float twice=0;
                for(int j=2;j<n;j++)
                {
                    var l=a[j-1]-a[0];var r=a[j]-a[0];
                    twice+=l.x*r.y-l.y*r.x;
                }
                if(Mathf.Abs(twice)>=.99999f)covered.Add(new Vector2Int(x,z));
            }
        }
        public bool Occupied(Island island,GridFrame local,Plot candidate,Func<Plot,Footprint> bounds,HashSet<string> ignored)
        {
            if(frame.origin!=local.origin||frame.step!=local.step||frame.yaw!=local.yaw||revision!=island.facilities.Revision)
            {
                cells.Clear();frame=local;revision=island.facilities.Revision;
                foreach(var p in island.plots)
                {
                    if(p.kind==Kind.Shell)continue;
                    var box=bounds(p);
                    Raster(box);
                    foreach(var c in covered)
                    {
                        if(!cells.TryGetValue(c,out var entries))cells[c]=entries=new();
                        entries.Add((p,box.center.y-box.half.y,box.center.y+box.half.y));
                    }
                }
            }
            var test=bounds(candidate);
            Raster(test);
            foreach(var c in covered)
            {
                if(!cells.TryGetValue(c,out var entries))continue;
                foreach(var e in entries)
                {
                    if(ignored.Contains(e.plot.id)||candidate.parentId==e.plot.id||
                        candidate.parentId!=null&&e.plot.Structure&&island.facilities.IsChild(candidate,e.plot.id))continue;
                    if(test.center.y-test.half.y<e.high-.005f&&test.center.y+test.half.y>e.low+.005f)return true;
                }
            }
            return false;
        }
    }
}