using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mode=PearlTide.Model.Buildings.ClimbingVinePart.Mode;
using Sample=PearlTide.Model.Buildings.ClimbingVinePart.Sample;

namespace PearlTide.Presentation
{
    // A short, bounded growth pass only when fertilised. Existing branches are never reprojected.
    public sealed class VineGrowth
    {
        const float Clearance=.05f, Stem=.016f, StandOff=.084f, Step=.21f;
        readonly Transform pot;
        readonly PhysicsScene scene;
        readonly List<Sample> tree;
        readonly VineBrush brush;
        bool thickened;
        readonly Collider[] overlaps=new Collider[48];
        readonly System.Random random;
        readonly float radius,gap;
        static readonly Vector3 Up=Vector3.up;
        readonly Matrix4x4 localToWorld;
        int strokeEnd;
        Vector3 World(int i)=>localToWorld.MultiplyPoint3x4(tree[i].point);
        Vector3 Normal(int i)=>pot.TransformDirection(tree[i].normal.normalized);
        float Noise()=> (float)random.NextDouble()*2-1;

        VineGrowth(Transform root,ClimbingVinePart data,VineBrush brush)
        {
            pot=root;this.brush=brush;
            localToWorld=root.localToWorldMatrix;
            scene=root.gameObject.scene.GetPhysicsScene();
            tree=data.samples;
            if(data.seed==0)data.seed=System.Guid.NewGuid().GetHashCode()|1;
            random=new System.Random(data.seed^tree.Count);
            float scale=pot.lossyScale.magnitude/1.73205f;
            radius=Clearance+Stem*Mathf.Max(1,Mathf.Max(pot.lossyScale.x,pot.lossyScale.y,pot.lossyScale.z))+.002f;
            gap=Mathf.Max(StandOff,radius+.014f*scale);
        }

        public static bool Feed(Transform root,ClimbingVinePart data,VineBrush brush)
        {
            if(brush.Strength<=0)return false;
            Physics.SyncTransforms();
            brush.BeginQuery();
            var growth=new VineGrowth(root,data,brush);
            int before=data.samples.Count;
            growth.Advance();
            if(data.samples.Count==1)data.samples.Clear();
            return data.samples.Count>before || growth.thickened;
        }

        bool Clear(Vector3 a,Vector3 b,float required=0)
        {
            int n=scene.OverlapCapsule(a,b,required>0?required:radius,overlaps,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(brush.Blocks(overlaps[i]))return false;
            return n<overlaps.Length;
        }

        byte FreeCrown(Vector3 a,Vector3 b,Vector3 outward,byte current=0)
        {
            var scale=pot.lossyScale;
            float extent=Mathf.Max(scale.x,scale.y,scale.z);
            var direction=pot.TransformVector(outward.normalized);
            for(byte size=6;size>current;size--)
            {
                float reach=ClimbingVine.Reach(size);
                var offset=direction*reach;
                if(Clear(a+offset,b+offset,Clearance+.002f+(reach+.005f)*extent))return size;
            }
            return current;
        }

        bool Append(ref int tip,Vector3 p,Vector3 normal,Mode mode,bool aroundLip=false)
        {
            if(tip>=0 && tree.Count>=strokeEnd)return false;
            var local=ClimbingVinePart.Millimetres(pot.InverseTransformPoint(p));
            var outward=ClimbingVinePart.Direction(pot.InverseTransformDirection(normal.normalized));
            byte foliage=0;
            p=pot.TransformPoint(local);
            if(aroundLip ? (p-brush.Center).sqrMagnitude>brush.Radius*brush.Radius : !brush.Contains(p))return false;
            if(tip>=0)
            {
                if((p-World(tip)).sqrMagnitude<.0004f || !Clear(World(tip),p))return false;
                if(Busy(p,.105f))return false;
                // The largest unobstructed crown envelope survives support removal.
                foliage=FreeCrown(World(tip),p,outward);
            }
            int thinning=tip<0?0:Mathf.Min(99,100-Mathf.RoundToInt(100*brush.Weight((World(tip)+p)*.5f)));
            tree.Add(new Sample {point=local,normal=outward,foliage=foliage,thinning=(byte)thinning,
                mode=mode,parent=tip});
            if(tip>=0)Occupy(p);
            tip=tree.Count-1;
            return true;
        }

        // The brush collects nearby support samples only when clicked. A short fan of
        // shoots competes for unused surface patches. No remote tip is ever advanced.
        readonly struct Site
        {
            public readonly Vector3 point,normal;
            public Site(Vector3 p,Vector3 n){point=p;normal=n;}
        }
        readonly List<Site> sites=new();
        readonly List<int> starts=new();
        // Only points near this stroke can affect spacing. Cell indices are
        // local to this list, independent of the saved parent indices.
        const float MaxSpacing=.23f;
        readonly List<(Vector3 point,int next)> occupied=new();
        readonly Dictionary<Vector3Int,int> heads=new();
        static Vector3Int Cell(Vector3 p)=>Vector3Int.FloorToInt(p*2.5f);
        void Occupy(Vector3 p)
        {
            int index=occupied.Count;
            var cell=Cell(p);
            occupied.Add((p,heads.TryGetValue(cell,out int prev)?prev:-1));
            heads[cell]=index;
        }
        void Rollback(int mark)
        {
            // Every appended point has one entry, unlike distant old points.
            int first=occupied.Count-(tree.Count-mark);
            for(int i=occupied.Count-1;i>=first;i--)heads[Cell(occupied[i].point)]=occupied[i].next;
            occupied.RemoveRange(first,occupied.Count-first);
            tree.RemoveRange(mark,tree.Count-mark);
        }

        void SampleSurface(Vector3 p,Vector3 direction,float range)
        {
            if(!brush.Probe(p,direction,range,out var hit))return;
            var n=hit.normal;
            // Physics uses the structural roof. The separate overlapping shingles and
            // eaves extend beyond it, so allow for the finish on the upper face.
            bool roof=hit.collider.TryGetComponent<HouseVisualPart>(out var part) && part.kind==HouseVisualPartKind.Roof;
            var point=hit.point+n*(roof ? gap+(n.y>.25f?.145f:.085f) : gap);
            if(!brush.Contains(point))return;
            foreach(var s in sites)if((s.point-point).sqrMagnitude<.0081f)return;
            if(Clear(point,point))sites.Add(new Site(point,n));
        }

        void Gather(Vector3 focus)
        {
            float r=brush.Radius;
            var n=brush.Normal;
            var axis=Vector3.Cross(n,Mathf.Abs(n.y)>.9f ? pot.right : Up).normalized;
            var other=Vector3.Cross(n,axis);
            float angle=Noise()*3f;
            // Cast through a sunflower disk both normal to the tool and from above.
            // The latter detects a sloping roof even if the post is beside its lip.
            int count=Mathf.Clamp(Mathf.RoundToInt(r*r*126.67f),42,690);
            for(int j=0;j<count;j++)
            {
                float a=j*2.399963f+angle;
                float u=r*Mathf.Sqrt((float)j/count);
                float x=u*Mathf.Cos(a),z=u*Mathf.Sin(a);
                var center=brush.Center;
                SampleSurface(center+axis*x+other*z+n*r,-n,2*r+.2f);
                if(Mathf.Abs(n.y)<.97f)SampleSurface(center+new Vector3(x,r,z),-Up,2*r+.2f);
                if(j%3==0)SampleSurface(center,(axis*Mathf.Cos(a)+other*Mathf.Sin(a)+n*Noise()).normalized,r+.2f);
            }
            // Sweeps from the outside in resolve supports narrower than the disk spacing.
            for(int j=0;j<23;j++)
            {
                var p=focus+Up*((j-7)*.135f);
                for(int k=0;k<12;k++)
                {
                    var dir=Quaternion.AngleAxis(30*k+Noise()*9,Up)*Vector3.forward;
                    SampleSurface(p,dir,1.15f);
                    SampleSurface(p+dir*.65f,-dir,.85f);
                }
            }
        }

        void Advance()
        {
            if(tree.Count==0)
            {
                int root=-1;
                var p=pot.TransformPoint(ClimbingVine.Bud);
                var dir=Quaternion.AngleAxis(180*Noise(),Up)*pot.forward;
                if(!Clear(p,p))
                {
                    for(int i=0;i<16;i++)
                    {
                        var side=Quaternion.AngleAxis(i*22.5f,Up)*dir;
                        if(!brush.Probe(p+side*.44f,-side,.45f,out var h))continue;
                        var exit=h.point+h.normal*gap;
                        if(!brush.Contains(exit) || !Clear(exit,exit))continue;
                        p=exit;dir=side;break;
                    }
                    if(!Clear(p,p))return;
                }
                if(!Append(ref root,p,dir,Mode.Seed))return;
            }

            int before=tree.Count;
            // Bound the cost of one click, including eaves and trailing tips.
            // Reserve room for those routes even after the surface pass fills.
            int budget=before+Mathf.RoundToInt(Mathf.Lerp(8,68,brush.Strength));
            strokeEnd=budget+32;
            float reach=brush.Radius+MaxSpacing;
            for(int i=0;i<before;i++)
            {
                var point=World(i);
                if((point-brush.Center).sqrMagnitude>reach*reach)continue;
                Occupy(point);
                if(brush.Contains(point))starts.Add(i);
            }
            if(starts.Count==0)return;
            // Plants saved with the original narrow blossom envelope can fill
            // available space on the next local stroke, without resampling on load.
            foreach(int i in starts)
            {
                var sample=tree[i];
                if(sample.parent<0 || !brush.Contains(World(sample.parent)))continue;
                var a=World(sample.parent);
                int dose=Mathf.RoundToInt(brush.VisibleWeight((a+World(i))*.5f)*100);
                if(dose<=0)continue;
                byte tier=sample.foliage==6?sample.foliage:FreeCrown(a,World(i),sample.normal,sample.foliage);
                if(tier==sample.foliage && sample.thinning==0)continue;
                sample.thinning=(byte)Mathf.Max(0,sample.thinning-dose);
                sample.foliage=tier;
                tree[i]=sample;
                thickened=true;
            }
            float Distance(int i)=>(World(i)-brush.Center).sqrMagnitude;
            starts.Sort((a,b)=>Distance(a).CompareTo(Distance(b)));
            if(before>1)WrapEave();
            Gather(World(starts[0]));

            // A clear approach to the clicked surface takes precedence over clinging
            // to the old pole. Nearby branch junctions may sprout as well as tips.
            int target=starts[0];
            // Keep enough steps to reach a support even at low concentration.
            bool seed=starts.Count==1 && starts[0]==0;
            var active=new List<int>(starts);
            bool joined=Bridge(ref target,seed);
            if(joined)active.Insert(0,target);
            // A shoot that has already found a wall should not carpet the floor
            // merely because the base of the pot falls inside the brush.
            if((joined && seed) || brush.Center.y>World(0).y+.25f)
                sites.RemoveAll(s=>s.point.y<World(0).y-.12f && s.normal.y>.5f);
            int attempts=0;
            for(int pass=0;pass<15 && tree.Count<budget && attempts<180;pass++)
            {
                bool grew=false;
                // Prefer the newest shoots but cycle over earlier stems to produce forks.
                int offset=random.Next(active.Count);
                int count=active.Count;
                for(int j=0;j<count;j++)
                {
                    if(++attempts>180)break;
                    int origin=active[(offset+j)%count];
                    if(origin==0)continue;
                    int tip=origin;
                    var s=tree[tip];
                    var dir=s.parent>=0?(World(tip)-World(s.parent)).normalized:Up;
                    var normal=Normal(tip);
                    var preferred=Vector3.ProjectOnPlane(brush.Center-World(tip),normal);
                    if(pass>0)dir=Quaternion.AngleAxis((Noise()>0?1:-1)*(42+Noise()*31),normal)*dir;
                    dir=(dir+preferred.normalized*.42f+Up*.36f).normalized;
                    int length=random.Next(4,10);
                    for(int k=0;k<length && tree.Count<budget;k++)
                    {
                        var from=World(tip);
                        if(!StepToSite(ref tip,dir))break;
                        dir=((World(tip)-from).normalized+dir*.55f+Up*.12f).normalized;
                        active.Add(tip);
                        grew=true;
                    }
                    if(grew)break;
                }
                if(!grew)break;
            }
            CurlOverTop(before);
            if(tree.Count>before && before>1)WrapEave(before);
            // Free ends can trail over a rim. Naked seedlings first clear the lip of
            // the pot, then settle on the ground if there is no usable support.
            if(before==tree.Count)
            {
                int tip=starts[0];
                var away=Vector3.ProjectOnPlane(Normal(tip),Up).normalized;
                if(away.sqrMagnitude<.01f)away=pot.forward;
                if(seed && !Append(ref tip,World(tip)+away*.34f,away,Mode.Hang))return;
                Trail(tip,away);
            }
            else
            {
                int trails=0;
                int end=tree.Count;
                for(int i=end-1;i>=before && trails<3;i--)
                {
                    if(Normal(i).y<.32f || tree[i].parent<0 || tree[i].mode==Mode.Crown)continue;
                    var outwards=Vector3.ProjectOnPlane(World(i)-World(tree[i].parent),Up).normalized;
                    var edge=World(i)+outwards*.22f;
                    if(brush.Probe(edge+Up*.1f,-Up,.52f,out _) || !brush.Contains(edge))continue;
                    int tip=i;
                    if(Append(ref tip,edge,outwards,Mode.Hang)){Trail(tip,outwards);trails++;}
                }
            }
        }
        void CurlOverTop(int before)
        {
            // At the last vertical sample a straight line to the roof can still
            // cross the support. Follow the outside of the cap before turning in.
            int end=tree.Count;
            int added=end-before;
            for(int j=0;j<added+starts.Count;j++)
            {
                int i=j<added?end-1-j:starts[j-added];
                if(tree[i].mode!=Mode.Climb)continue;
                var p=World(i);
                var n=Vector3.ProjectOnPlane(Normal(i),Up).normalized;
                if(!brush.Probe(p,-n,gap+.05f,out var side))continue;
                var inside=side.point-n*.085f;
                if(!brush.Probe(inside+Up*.47f,-Up,.5f,out var cap) ||
                   cap.collider!=side.collider || cap.normal.y<.7f)continue;
                var upper=cap.point+Up*gap;
                var corner=new Vector3(p.x,upper.y,p.z);
                // Looking at the post from below can hide the flat cap but not
                // its outer corner. That corner is itself a valid next growth tip.
                if(!brush.Contains(corner))continue;
                int tip=i;
                if(!Append(ref tip,corner,n,Mode.Crown))continue;
                if(brush.Contains(upper))Append(ref tip,upper,Up,Mode.Crown);
                return;
            }
        }

        bool Bridge(ref int tip,bool seed)
        {
            // A bridge is only allowed to join two visible points of this brush.
            // A high waypoint lets a shoot curl over the lip instead of cutting through it.
            float best=float.MaxValue;
            int source=-1;
            Site chosen=default;
            Vector3 bend=default;
            foreach(var site in sites)
            {
                if(seed && site.normal.y>.6f && site.point.y<World(0).y)continue;
                float aim=Vector3.Distance(site.point,brush.Center);
                if(aim>1.25f || Busy(site.point,.125f))continue;
                foreach(int i in starts)
                {
                    var a=World(i);
                    float length=Vector3.Distance(a,site.point);
                    if(length>1.38f || length<.115f)continue;
                    float score=aim+length*.43f-Mathf.Clamp(site.point.y-a.y,-1,1)*.24f;
                    if(!seed && Vector3.Dot(site.normal,brush.Normal)>.72f)score-=.2f;
                    if(!seed && site.normal.y>.25f && site.point.y>a.y+.12f)score-=.42f;
                    if(score>=best)continue;
                    var mid=Vector3.Lerp(a,site.point,.53f);
                    if(length>.38f)
                    {
                        mid.y=Mathf.Max(a.y,site.point.y)+.09f;
                        if(!brush.Contains(mid) || !Clear(a,mid) || !Clear(mid,site.point))
                        {
                            mid=Vector3.Lerp(a,site.point,.5f);
                            if(!brush.Contains(mid) || !Clear(a,site.point))continue;
                        }
                    }
                    else if(!Clear(a,site.point))continue;
                    best=score;chosen=site;source=i;bend=mid;
                }
            }
            if(source<0)return false;
            tip=source;
            if((World(tip)-chosen.point).magnitude>.38f)
            {
                var from=World(tip);
                for(int i=1;i<=2;i++)
                {
                    var next=Vector3.Lerp(from,bend,i*.5f);
                    if(Vector3.Distance(World(tip),next)>.113f && !Busy(next,.11f))
                        Append(ref tip,next,chosen.normal,Mode.Spread);
                }
            }
            return Append(ref tip,chosen.point,chosen.normal,Surface(chosen.normal)) || tip!=source;
        }

        static Mode Surface(Vector3 n)=>n.y>.65f?Mode.Ground:Mathf.Abs(n.y)<.35f?Mode.Climb:Mode.Spread;

        bool Busy(Vector3 p,float spacing)
        {
            var r=Vector3.one*spacing;
            var lo=Cell(p-r);var hi=Cell(p+r);
            for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++)for(int z=lo.z;z<=hi.z;z++)
            {
                if(!heads.TryGetValue(new Vector3Int(x,y,z),out int j))continue;
                for(;j>=0;j=occupied[j].next)
                    if((p-occupied[j].point).sqrMagnitude<spacing*spacing)return true;
            }
            return false;
        }

        bool StepToSite(ref int tip,Vector3 heading)
        {
            var p=World(tip);
            float best=float.NegativeInfinity;
            Site choice=default;
            foreach(var s in sites)
            {
                var delta=s.point-p;
                float d=delta.magnitude;
                if(d<.125f || d>.345f)continue;
                float alignment=Vector3.Dot(heading,delta/d);
                if(alignment<-.38f)continue;
                float score=alignment-.95f*Mathf.Abs(d-.195f)+Noise()*.32f
                    +.23f*Vector3.Dot(Normal(tip),s.normal)-.42f*Mathf.Abs(Vector3.Dot(delta/d,s.normal));
                if(score<=best)continue;
                float weight=brush.Weight(s.point);
                float spacing=Mathf.Max(.135f,Mathf.Min(d*.95f,Mathf.Lerp(MaxSpacing,.135f,weight)));
                if(Busy(s.point,spacing) || Busy((s.point+p)*.5f,.057f) || !Clear(p,s.point))continue;
                best=score;choice=s;
            }
            return best>float.NegativeInfinity && Append(ref tip,choice.point,choice.normal,Surface(choice.normal));
        }

        void Trail(int tip,Vector3 side)
        {
            int length=random.Next(3,8);
            for(int i=0;i<length;i++)
            {
                var p=World(tip);
                if(brush.Probe(p,-Up,Step+gap,out var h))
                {
                    if(Append(ref tip,h.point+h.normal*gap,h.normal,Mode.Ground))
                        for(int j=0;j<4;j++)if(!StepToSite(ref tip,side))break;
                    break;
                }
                var sway=Vector3.Cross(Up,side)*(.048f*Noise());
                if(!Append(ref tip,p-Up*Step+side*.028f+sway,side,Mode.Hang))break;
            }
        }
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
