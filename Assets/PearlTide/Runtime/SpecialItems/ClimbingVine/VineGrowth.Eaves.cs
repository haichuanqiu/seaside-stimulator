using UnityEngine;
using Mode=PearlTide.Model.Buildings.ClimbingVinePart.Mode;

namespace PearlTide.Presentation
{
    public sealed partial class VineGrowth
    {
        bool OnRoof(Vector3 point,out RaycastHit roof)
        {
            return brush.Probe(point+Up*1.24f,-Up,1.72f,out roof) && roof.normal.y>.22f &&
                roof.collider.TryGetComponent<HouseVisualPart>(out var part) && part.kind==HouseVisualPartKind.Roof;
        }

        // Never activate a hidden shoot. Only a NEW continuous path can reach the
        // opposite face, with every chord swept around the fascia, inside the brush.
        void WrapEave(int begin=-1)
        {
            if(strokeEnd-tree.Count<6)return;
            int count=begin<0?starts.Count:tree.Count-begin;
            int probes=0;
            for(int j=0;j<count && probes<9;j++)
            {
                int index=begin<0?starts[j]:begin+j;
                Vector3 a=World(index);
                if(!brush.Contains(a) || !OnRoof(a,out var overhead))continue;
                if(overhead.point.y<a.y-.02f || overhead.point.y-a.y>.92f)continue;
                probes++;
                var forward=Vector3.ProjectOnPlane(Normal(index),Up);
                if(forward.sqrMagnitude<.15f)forward=pot.forward;
                forward.Normalize();
                // Start with the wall's exterior normal. On a gable this is usually
                // perpendicular to the slope, unlike a search along the gradient.
                for(int k=0;k<12;k++)
                {
                    var dir=Quaternion.AngleAxis(((k+1)/2)*(k%2==0?-30:30),Up)*forward;
                    float d=.13f;
                    for(;d<1.16f && OnRoof(a+dir*d,out _);d+=.13f){}
                    if(d>=1.16f || d>brush.Radius+.18f)continue;
                    float lo=d-.13f,hi=d;
                    var top=overhead;
                    for(int it=0;it<5;it++)
                    {
                        float mid=(lo+hi)*.5f;
                        if(OnRoof(a+dir*mid,out var h)){lo=mid;top=h;}else hi=mid;
                    }
                    if(RouteOver(index,dir,top))return;
                }
            }
        }

        bool RouteOver(int index,Vector3 dir,RaycastHit top)
        {
            var a=World(index);
            var outside=top.point+dir*.21f;
            var bottom=outside;
            bottom.y=Mathf.Min(a.y,top.point.y-.26f);
            var shoulder=outside+Up*.24f;
            var landing=top.point+top.normal*(gap+.155f);
            float r2=brush.Radius*brush.Radius;
            bool InRange(Vector3 pt)=>(pt-brush.Center).sqrMagnitude<r2;
            if(!InRange(bottom) || !InRange(shoulder) || !InRange(landing) || Busy(landing,.135f))return false;
            if(!Clear(a,bottom) || !Clear(bottom,shoulder) || !Clear(shoulder,landing))return false;

            int tip=index;
            int mark=tree.Count;
            bool Link(Vector3 to,Vector3 normal,Mode mode)
            {
                var from=World(tip);
                int pieces=Mathf.CeilToInt(Vector3.Distance(from,to)/.28f);
                for(int i=1;i<=pieces;i++)
                    if(!Append(ref tip,Vector3.Lerp(from,to,i/(float)pieces),normal,mode,true))return false;
                return true;
            }
            if(!Link(bottom,dir,Mode.Climb) || !Link(shoulder,dir,Mode.Crown) || !Link(landing,top.normal,Mode.Crown))
            {
                Rollback(mark);
                return false;
            }
            // Leave several exposed growing tips on the upper side for the next stroke.
            int crown=tip;
            for(int k=-1;k<=1;k++)
            {
                tip=crown;
                var inward=Quaternion.AngleAxis(k*54,Up)*-dir;
                for(int i=1;i<=3;i++)
                {
                    if(!OnRoof(top.point+inward*(i*.21f),out var h) ||
                       !Append(ref tip,h.point+h.normal*(gap+.155f),h.normal,Mode.Spread,true))break;
                }
            }
            return true;
        }
    }
}
