using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // The route search only needs walkability and the poses of two service points.
    public interface IGuestTerrain
    {
        int Revision { get; }
        bool Blocks(Vector3 point);
        float HeightAt(Vector3 point);
        bool AllowsTransfer { get; }
        bool TryLobbyPoint(float x, float z, out Vector3 position);
    }

    [Serializable] public class Demonstration
    {
        public string key;
        public Vector3 from,to;
        public List<Vector3> line=new();
        public float Radius=>Vector3.Distance(from,to)*.5f+5;
        public float Limit=>Vector3.Distance(from,to)*2+10;
        public bool Inside(Vector3 p)=>Flat(p,(from+to)*.5f)<=Radius;
        public static float Flat(Vector3 a,Vector3 b){a.y=b.y=0;return Vector3.Distance(a,b);}
    }

    public sealed class FacilityRoutes
    {
        readonly IGuestTerrain facilities;
        readonly List<Demonstration> saved;
        readonly Dictionary<Booking,Demonstration> failures=new();
        public event Action<Booking> Blocked;
        public Booking teaching;
        public Demonstration recording;
        float distance;
        public int Remaining=>recording==null?0:Mathf.CeilToInt(recording.Limit-distance);
        public FacilityRoutes(IGuestTerrain world,List<Demonstration> lines){facilities=world;saved=lines;}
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
            return Find(guest,key,goal,optional,out _);
        }

        internal List<Vector3> Find(Booking guest,string key,Vector3 goal,bool optional,out bool ferry)
        {
            ferry=false;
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
            if(line==null && !optional && facilities.AllowsTransfer)
            {
                line=Search(r,true);
                ferry=line!=null;
            }
            if(line!=null||optional)Forget(guest);
            else
            {
                bool notify=!Failed(guest);
                failures[guest]=r;
                if(notify)Blocked?.Invoke(guest);
            }
            return line;
        }
        // Search both ends of the same half-metre grid. A detached deck runs out
        // of neighbours quickly, even if the other endpoint is on a large island.
        // The demonstration circle and recording length only constrain player input.
        sealed class Frontier
        {
            readonly Vector2Int goal;
            readonly SortedSet<(int score,int left,int x,int y)> open=new();
            readonly Dictionary<Vector2Int,int> costs=new();
            readonly HashSet<Vector2Int> closed=new();
            public readonly Dictionary<Vector2Int,Vector2Int> parent=new();

            public Frontier(Vector2Int start,Vector2Int goal)
            {
                this.goal=goal;
                Visit(start,start,0);
            }

            public bool CanImprove(Vector2Int cell,int cost) =>
                !closed.Contains(cell) && (!costs.TryGetValue(cell,out int old) || old>cost);

            public void Visit(Vector2Int cell,Vector2Int previous,int cost)
            {
                int left=Mathf.Abs(cell.x-goal.x)+Mathf.Abs(cell.y-goal.y);
                costs[cell]=cost;
                parent[cell]=previous;
                // Weight distance to avoid flooding the beach while looking for a pier.
                open.Add((cost+2*left,left,cell.x,cell.y));
            }

            public bool Pop(out Vector2Int cell,out int cost)
            {
                while(open.Count>0)
                {
                    var next=open.Min;
                    open.Remove(next);
                    cell=new Vector2Int(next.x,next.y);
                    if(!closed.Add(cell))continue;
                    cost=costs[cell];
                    return true;
                }
                cell=default;cost=0;
                return false;
            }
        }

        static readonly Vector2Int[] Neighbours={Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
        const float Step=.5f;
        const float MaxRise=.32f;
        internal const float WaterLine=-.25f;
        const int SearchBudget=32000;

        List<Vector3> Search(Demonstration r,bool allowTransfer=false)
        {
            if(facilities.Blocks(r.to))return null;
            var delta=(r.to-r.from)/Step;
            var end=new Vector2Int(Mathf.RoundToInt(delta.x),Mathf.RoundToInt(delta.z));
            if(end==default)return new List<Vector3>{r.to};
            var forward=new Frontier(default,end);
            var reverse=new Frontier(end,default);
            var heights=new Dictionary<Vector2Int,float>();

            Vector3 At(Vector2Int c)=>c==end ? r.to : r.from+new Vector3(c.x*Step,0,c.y*Step);
            float Height(Vector2Int c)
            {
                if(heights.TryGetValue(c,out float h))return h;
                var p=At(c);
                h=c!=default && c!=end && facilities.Blocks(p) ? float.NegativeInfinity :
                    allowTransfer ? 0 : facilities.HeightAt(p);
                heights.Add(c,h);
                return h;
            }
            if(Height(default)<WaterLine || Height(end)<WaterLine)return null;
            Vector3 Waypoint(Vector2Int cell)
            {
                var p=At(cell);
                if(!allowTransfer)p.y=Height(cell);
                return p;
            }

            for(int count=0;count<SearchBudget;count++)
            {
                bool outbound=(count&1)==0;
                var side=outbound?forward:reverse;
                var other=outbound?reverse:forward;
                if(!side.Pop(out var cell,out int cost))return null;
                if(other.parent.ContainsKey(cell))
                {
                    var path=new List<Vector3>();
                    for(var c=cell;c!=default;c=forward.parent[c])path.Add(Waypoint(c));
                    path.Reverse();
                    for(var c=cell;c!=end;) { c=reverse.parent[c];path.Add(Waypoint(c)); }
                    return path;
                }
                float here=Height(cell);
                // At a narrowing (e.g. the lip of a pier), two supported grid
                // points can still straddle a cutout. Check that edge halfway.
                bool exposed=false;
                foreach(var offset in Neighbours)
                    if(Height(cell+offset)<WaterLine){exposed=true;break;}
                foreach(var offset in Neighbours)
                {
                    var next=cell+offset;
                    float there=Height(next);
                    // A deck above shallow water can only be left where it meets
                    // the beach. Prefer dry sand to wading at the waterline.
                    if(there<WaterLine || Mathf.Abs(there-here)>MaxRise)continue;
                    // Give guests room to turn at a landing. Narrow bridges
                    // remain usable when there is no inset route.
                    int nextCost=cost+1+(there<0?4:0)+(exposed && !allowTransfer?4:0);
                    if(!side.CanImprove(next,nextCost))continue;
                    if(exposed && !allowTransfer)
                    {
                        float mid=facilities.HeightAt((At(cell)+At(next))*.5f);
                        if(mid<WaterLine || Mathf.Abs(mid-here)>MaxRise || Mathf.Abs(mid-there)>MaxRise)continue;
                    }
                    side.Visit(next,cell,nextCost);
                }
            }
            return null;
        }
    }
}
