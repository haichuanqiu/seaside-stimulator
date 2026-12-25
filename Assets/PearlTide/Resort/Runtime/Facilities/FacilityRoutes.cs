using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    [Serializable] internal class Demonstration
    {
        public string key;
        public Vector3 from,to;
        public List<Vector3> line=new();
        public float Radius=>Vector3.Distance(from,to)*.5f+5;
        public float Limit=>Vector3.Distance(from,to)*2+10;
        public bool Inside(Vector3 p)=>Flat(p,(from+to)*.5f)<=Radius;
        public static float Flat(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
    }

    internal sealed class FacilityRoutes
    {
        readonly Facilities facilities;
        readonly List<Demonstration> saved;
        readonly Dictionary<Booking,Demonstration> failures=new();
        public event Action<Booking> Blocked;
        public Booking teaching;
        public Demonstration recording;
        float distance;
        public int Remaining=>recording==null?0:Mathf.CeilToInt(recording.Limit-distance);
        public FacilityRoutes(Facilities world,List<Demonstration> lines){facilities=world;saved=lines;}
        public bool Failed(Booking b)=>failures.ContainsKey(b);
        public Demonstration Failure(Booking b)=>failures.TryGetValue(b,out var r)?r:null;
        public void Forget(Booking b)
        {
            failures.Remove(b);
            if(teaching==b)Cancel();
        }
        public void Cancel(){teaching=null;recording=null;}
        public bool Begin(Booking b)
        {
            if(!failures.TryGetValue(b,out var r))return false;
            recording=r;teaching=b;r.line.Clear();distance=0;return true;
        }
        public int Sample(Vector3 pos)
        {
            var r=recording;
            if(r==null)return 0;
            if(r.line.Count==0)
            {
                if(Demonstration.Flat(pos,r.from)<.95f)r.line.Add(r.from);
                return 0;
            }
            float step=Vector3.Distance(pos,r.line[^1]);
            if(!r.Inside(pos)||step>2||distance+step>r.Limit){Cancel();return -1;}
            if(step>.22f){distance+=step;r.line.Add(pos);}
            if(Demonstration.Flat(pos,r.to)>.5f)return 0;
            if(distance+Vector3.Distance(r.line[^1],r.to)>r.Limit){Cancel();return -1;}
            r.line.Add(r.to);
            saved.RemoveAll(s=>s.key==r.key);saved.Add(r);
            Forget(teaching);
            return 1;
        }
        public List<Vector3> Find(Booking guest,string key,Vector3 goal,bool optional=false)
        {
            var start=guest.position;
            var demo=saved.Find(s=>s.key==key&&Demonstration.Flat(s.to,goal)<.2f&&s.line.Count>1);
            if(demo!=null)
            {
                int first=demo.line.FindIndex(p=>Demonstration.Flat(start,p)<.65f);
                if(first>=0){Forget(guest);return demo.line.GetRange(first+1,demo.line.Count-first-1);}
            }
            var r=new Demonstration{key=key,from=start,to=goal};
            var line=Search(r);
            // Prefer a walkable deck. Isolated overwater services can dispatch
            // the same tender used for arrivals, without treating water as ground.
            if(line==null && !optional && facilities.Host(Kind.Pier)?.service==true)
                line=Search(r,true);
            if(line!=null||optional)Forget(guest);
            else
            {
                bool notify=!Failed(guest);
                failures[guest]=r;
                if(notify)Blocked?.Invoke(guest);
            }
            return line;
        }
        // Each leg has its own endpoints and walking budget. The search grid is independent of the build tool.
        List<Vector3> Search(Demonstration r,bool allowTransfer=false)
        {
            if(facilities.Blocks(r.to))return null;
            var pier=facilities.Host(Kind.Pier);
            var parents=new Dictionary<Vector2Int,Vector2Int>();
            var steps=new Dictionary<Vector2Int,int>();
            var closed=new HashSet<Vector2Int>();
            var open=new SortedSet<(int score,int left,int x,int y)>();
            var delta=(r.to-r.from)*2;
            int gx=Mathf.RoundToInt(delta.x),gy=Mathf.RoundToInt(delta.z);
            int H(Vector2Int p)=>Mathf.Abs(p.x-gx)+Mathf.Abs(p.y-gy);
            Vector3 At(Vector2Int c)=>r.from+new Vector3(c.x*.5f,0,c.y*.5f);
            open.Add((H(default),H(default),0,0));steps[default]=0;
            while(open.Count>0&&closed.Count<32000)
            {
                var first=open.Min;open.Remove(first);
                var c=new Vector2Int(first.x,first.y);
                if(!closed.Add(c))continue;
                if(H(c)==0)
                {
                    var path=new List<Vector3>{r.to};
                    while(c!=default){path.Add(At(c));c=parents[c];}
                    path.Reverse();return path;
                }
                int cost=steps[c]+1;
                void Add(Vector2Int d)
                {
                    var n=c+d;
                    if(closed.Contains(n)||steps.TryGetValue(n,out var prev)&&cost>=prev)return;
                    int left=H(n);
                    if(cost+left>r.Limit*2)return;
                    var p=At(n);
                    if(!r.Inside(p)||facilities.Blocks(p)||
                        !allowTransfer && facilities.terrain(p)<-.25f&&(pier==null||Demonstration.Flat(p,pier.position)>3.7f))
                    {closed.Add(n);return;}
                    parents[n]=c;steps[n]=cost;
                    open.Add((cost+left,left,n.x,n.y));
                }
                Add(Vector2Int.up);Add(Vector2Int.down);Add(Vector2Int.left);Add(Vector2Int.right);
            }
            return null;
        }
    }
}