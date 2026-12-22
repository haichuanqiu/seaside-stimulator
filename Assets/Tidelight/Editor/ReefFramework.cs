using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Tidelight.Editor.Growth;

namespace Tidelight.Editor
{
    enum Growth { Stag, Table, Brain, Leaf, Bloom, Elk, Rose, Fork, Palm, Lettuce, Floret, Labyrinth }

    // Positions, attachment heights and extents in centimetres before fitting
    // the planting footprint. Each line describes a distinct living colony.
    sealed class ReefFramework
    {
        readonly struct Site
        {
            public readonly Growth habit;
            public readonly Vector3 p,size;
            public readonly float yaw;
            public Site(Growth habit,int x,int z,int up,int rx,int rz,int height,int yaw)
            {
                this.habit=habit;
                p=new Vector3(x,up,z)*.01f;
                size=new Vector3(rx,height,rz)*.01f;
                this.yaw=yaw;
            }
        }
        readonly List<Site> sites=new();
        void Add(Growth h,int x,int z,int up,int rx,int rz,int height,int yaw=0)=>
            sites.Add(new Site(h,x,z,up,rx,rz,height,yaw));

        void Contour(AdultShape shape)
        {
            switch(shape)
            {
                // Species reefs: one unmistakable silhouette with younger
                // colonies following its broken shoulders. Sizes are radii.
                case AdultShape.Thicket:
                    Add(Fork,-24,19,17,60,43,93,24); Add(Fork,39,9,8,48,33,48,-36);
                    Add(Fork,-51,-31,4,35,27,40,60); Add(Fork,14,-41,5,30,23,29);
                    Add(Fork,61,-25,3,26,18,21); Add(Fork,12,49,10,31,19,43);
                    Add(Fork,-18,-59,2,19,14,13);break;
                case AdultShape.Shelf:
                    Add(Table,-10,9,74,88,63,15,18); Add(Table,42,27,47,48,36,11,-16);
                    Add(Table,-47,-22,38,44,35,9,24); Add(Table,24,-34,24,54,30,10,-32);
                    Add(Table,-54,32,17,36,24,8,53); Add(Table,-38,-52,9,32,20,6,-17);
                    Add(Table,54,-17,10,33,23,6); Add(Table,3,51,8,29,19,5);break;
                case AdultShape.Maze:
                    Add(Labyrinth,-16,10,3,62,53,78,18); Add(Labyrinth,51,-4,2,39,34,42,-32);
                    Add(Labyrinth,-46,-35,1,35,27,32,25); Add(Labyrinth,-51,43,2,30,23,39);
                    Add(Labyrinth,17,-43,2,27,20,19); Add(Labyrinth,49,37,2,25,18,25);
                    Add(Labyrinth,-6,-61,1,17,14,14);break;
                case AdultShape.Scroll:
                    Add(Lettuce,-16,8,17,74,60,66,-27); Add(Lettuce,45,-18,7,48,34,37,23);
                    Add(Lettuce,-42,-41,6,39,28,32,-47); Add(Lettuce,38,38,9,40,31,45);
                    Add(Lettuce,-55,37,6,31,27,27); Add(Lettuce,9,-61,4,31,21,19);break;
                case AdultShape.Bloom:
                    Add(Floret,9,13,22,51,43,53); Add(Floret,-49,17,17,39,32,43,38);
                    Add(Floret,51,-19,13,34,28,43); Add(Floret,-14,-34,7,43,34,46,-13);
                    Add(Floret,42,42,7,31,26,27); Add(Floret,-59,-25,5,25,21,22);
                    Add(Floret,4,42,11,27,22,35); Add(Floret,22,-60,3,24,16,17); Add(Floret,-37,51,5,22,18,26);break;
                case AdultShape.Antler:
                    Add(Palm,-13,8,14,82,48,97,-10); Add(Palm,42,-22,6,53,30,42,-47);
                    Add(Palm,-46,-37,5,42,26,37,23); Add(Palm,9,44,9,47,22,56,49);
                    Add(Palm,-55,25,3,33,23,32); Add(Palm,4,-58,3,27,17,21);break;
                case AdultShape.Terraces: // low tidal benches
                    Add(Table,-34,20,34,54,42,11,22); Add(Leaf,-57,-20,5,27,21,22);
                    Add(Table,34,1,20,54,35,8,32); Add(Table,9,-40,9,32,21,6);
                    Add(Leaf,52,33,4,24,25,29);break;
                case AdultShape.Flowers: // two bouquets separated by a notch
                    Add(Bloom,-29,8,27,39,37,59); Add(Rose,37,-11,6,43,36,48);
                    Add(Leaf,-42,-34,10,28,24,34); Add(Bloom,34,40,8,26,20,28);
                    Add(Bloom,5,-48,3,16,15,14);break;
                case AdultShape.Diadem: // high prongs above splayed wings
                    Add(Stag,-13,14,31,34,30,89); Add(Stag,19,-8,13,25,23,58);
                    Add(Elk,-51,-19,19,42,25,33,12); Add(Elk,52,19,23,39,32,41,-24);
                    Add(Elk,-2,-44,5,25,23,20);break;
                case AdultShape.Forest: // staggered spires, slot canyon between them
                    Add(Stag,-30,19,62,39,34,88); Add(Stag,28,38,26,29,26,69);
                    Add(Stag,39,-13,16,28,25,52); Add(Stag,-44,-30,9,24,21,40);
                    Add(Elk,-5,-46,7,24,17,27); Add(Table,-32,-12,51,27,21,6);
                    Add(Elk,-56,5,37,29,24,39); Add(Bloom,6,-10,12,17,14,18);break;
                case AdultShape.Cascade: // asymmetric cantilevers growing from a steep wall
                    Add(Table,-24,18,105,65,48,14,12); Add(Table,30,-8,78,56,40,10,-9);
                    Add(Table,-42,-19,56,46,32,9); Add(Table,53,23,37,36,29,7);
                    Add(Table,16,-36,24,39,24,7,-8); Add(Leaf,-46,30,9,31,22,30);
                    Add(Bloom,-19,-48,6,23,20,19); Add(Leaf,14,41,49,20,17,24);break;
                case AdultShape.Rosette: // large ruffles on one shoulder, satellite cups below
                    Add(Rose,-31,13,27,58,47,72,-33); Add(Rose,34,-18,11,42,31,40,27);
                    Add(Leaf,48,29,11,29,27,57); Add(Rose,-34,-42,5,28,24,26);
                    Add(Rose,8,56,6,22,19,19); Add(Bloom,67,-33,3,15,11,14);break;
                case AdultShape.Atoll: // horseshoe with a deep inlet and an outlying spur
                    Add(Elk,-51,-12,14,38,32,45); Add(Table,-28,30,51,51,36,9,-29);
                    Add(Bloom,11,42,8,28,24,32); Add(Stag,49,15,12,37,30,65,14);
                    Add(Leaf,48,-34,6,31,21,35); Add(Brain,-24,-46,6,23,23,19);
                    Add(Table,6,5,21,27,21,6);break;
                case AdultShape.Garden:
                    Add(Rose,46,8,6,44,29,36,12); Add(Brain,-20,28,6,31,22,33);
                    Add(Bloom,-53,-10,8,34,31,23); Add(Table,2,-22,13,31,27,7);
                    Add(Bloom,15,49,4,16,14,14);break;
                case AdultShape.Coppice:
                    Add(Stag,24,8,19,38,35,79); Add(Table,-24,-15,32,51,35,10);
                    Add(Leaf,-52,32,8,27,26,32); Add(Bloom,58,-30,4,21,19,19);
                    Add(Elk,-6,46,11,31,21,33);break;
                default:throw new ArgumentOutOfRangeException(nameof(shape));
            }
        }

        readonly List<Vector3> points=new();
        readonly List<Color32> tone=new();
        readonly List<int> faces=new();
        readonly System.Random rng;
        readonly Dictionary<(Growth,int),ColonySculpt> library;
        readonly BranchSkin field=new BranchSkin(124);
        static readonly Vector3 Y=Vector3.up;
        float R()=>(float)rng.NextDouble();
        static Vector3 Dir(float a)=>new(Cos(a),0,Sin(a));

        public ReefFramework(AdultShape shape,Dictionary<(Growth,int),ColonySculpt> library)
        {
            rng=new System.Random(3121+271*(int)shape);
            this.library=library;
            Contour(shape);
        }

        // Each attachment grows its own support. High shelves cantilever
        // beyond the columns. Low patches are rooted directly in the sand.
        void Skeleton(Site s)
        {
            Vector3 p=s.p;
            var d=new Vector3(p.x,0,p.z);
            var foot=d*(s.habit==Table?.53f:.9f)-Y*.095f;
            float w=Clamp(Min(s.size.x,s.size.z)*.52f,.072f,.19f);
            var mid=Vector3.Lerp(foot,p,.54f)+Dir(R()*6.28f)*(.035f+.07f*p.y);
            field.Limb(foot,mid,w*1.14f,w*.77f,1,0);
            bool plate=s.habit==Table;
            var top=plate?p-Y*.038f:p;
            field.Limb(mid,top,w*.86f,plate?.044f:w*.64f,1,0);
            for(int j=0;j<8;j++)
            {
                float t=R()*(plate?.69f:1);
                var q=t<.5f?Vector3.Lerp(foot,mid,t*2):Vector3.Lerp(mid,p,t*2-1);
                var reach=Dir(R()*6.28f)*w*(.59f+.48f*R());
                field.Limb(q,q+reach,w*.54f,w*(.28f+.22f*R()),1,0);
            }
            for(int j=0;j<6;j++)
            {
                var scatter=Dir(R()*6.28f)*w*(1+R());
                var q=foot+scatter+Y*.072f;
                field.Limb(q,q+Y*.04f,.044f+.047f*R(),.04f,1,0);
            }
            if(s.habit==Table)
            {
                for(int j=0;j<6;j++)
                {
                    var b=Dir(j*2.4f);
                    var outside=Vector3.Scale(b,s.size)*.48f;
                    field.Limb(top,p+Quaternion.Euler(0,s.yaw,0)*outside+Y*(s.size.y*.36f-.026f),w*.34f,.024f,1,0);
                }
            }
            // Small growths occupy free outer faces of the stanchion.
            int count=p.y>.3f?6:2;
            for(int j=0;j<count;j++)
            {
                float t=(j+.35f)/count;
                float u=.17f+.57f*t;
                var q=p.y>.3f?(u<.5f?Vector3.Lerp(foot,mid,u*2):Vector3.Lerp(mid,top,u*2-1)):foot+Y*.111f;
                var dir=Dir(j*2.4f+Atan2(d.z,d.x)+R()*.84f);
                var perch=q+dir*w*(1.13f+.63f*R());
                if(perch.y<.016f)perch.y=.016f;
                if(sites.Exists(other=>(perch-other.p).sqrMagnitude<.012f))continue;
                field.Limb(q,perch,w*.58f,.047f,1,0);
                fringe.Add((perch,dir));
            }
        }
        readonly List<(Vector3 p,Vector3 d)> fringe=new();
        void Encrust(Vector3 p,Vector3 d)
        {
            float extent=.081f+.085f*R();
            var side=Vector3.Cross(d,Y);
            if(R()<.45f)
            {
                for(int k=-6;k<=6;k++)
                {
                    float a=k*.206f;
                    var tip=p+(d*Cos(a)+side*Sin(a))*extent*(.9f+.26f*R())+Y*(.031f+.009f*Sin(5*a));
                    field.Limb(p,tip,.029f,.016f,1,.82f);
                }
                return;
            }
            bool brain=R()<.46f;
            for(int k=0;k<10;k++)
            {
                var v=Dir(k*2.4f)*Sqrt(k*.1f);
                var end=p+v*extent*.7f+d*.035f+Y*extent*(1.15f-.044f*k+.32f*R());
                field.Limb(p,end,.031f,brain?.036f:.014f,1,brain?.61f:1);
            }
        }

        public Mesh Build(AdultShape shape)
        {
            // Connect neighbours along the reef floor with low broken ridges.
            // Keep the longest gap open as an inlet, never close a circular rim.
            for(int i=0;i<sites.Count;i++)
            {
                var site=sites[i];
                Skeleton(site);
                var a=site.p;a.y=.028f;
                float best=.93f;
                var b=a;
                for(int j=0;j<i;j++)
                {
                    var q=sites[j].p;q.y=a.y;
                    float gap=(q-a).magnitude;
                    if(gap>=best)continue;
                    best=gap;b=q;
                }
                if(b==a)continue;
                var mid=(a+b)*.5f+Dir(R()*PI*2)*.081f+Y*(R()*.086f);
                field.Limb(a,mid,.124f,.081f,1,0);
                field.Limb(mid,b,.093f,.131f,1,0);
                var dir=Vector3.Cross(Y,b-a).normalized;
                for(int j=0;j<6;j++)
                {
                    var q=Vector3.Lerp(a,b,R())+dir*(R()-.5f)*.25f;
                    field.Limb(q-Y*.067f,q,.083f,.045f+R()*.049f,1,0);
                }
                fringe.Add((mid+Y*.058f,dir));
            }
            field.Weather();
            field.Fringe=true;
            if(shape!=AdultShape.Maze)
                foreach(var sprig in fringe)Encrust(sprig.p,sprig.d);
            foreach(var site in sites)
                if(site.habit==Table)field.UnderTable(site.p,site.size,site.yaw);
            field.Extract(points,tone,faces);
            for(int i=0;i<points.Count;i++)
            {
                if(shape==AdultShape.Maze)points[i]=Vector3.Scale(points[i],new Vector3(.93f,.36f,.93f));
                var c=tone[i];
                c.a=(byte)(c.r*.72f);
                c.g=(byte)(255*Clamp01(.68f+points[i].y*.49f));
                tone[i]=c;
            }
            List<Vector2> uv=shape==AdultShape.Maze?new List<Vector2>(new Vector2[points.Count]):null;
            int siteId=0;
            foreach(var site in sites)
            {
                int quality=site.size.x>.42f||site.size.y>.56f?1:0;
                var key=(site.habit,quality);
                if(!library.TryGetValue(key,out var patch))
                    library[key]=patch=new ColonySculpt(site.habit,quality);
                float turn=site.habit==Table?0:site.habit==Palm?R()*16-8:R()*74-37;
                float cant=(int)site.habit>=(int)Fork?R()*14-7:0;
                var spin=Quaternion.Euler(cant,site.yaw+turn,-cant*.63f);
                patch.Append(points,tone,faces,site.p,spin,site.size,R(),siteId++,uv);
            }
            float r=0;
            foreach(var p in points)r=Max(r,p.x*p.x+p.z*p.z);
            float scale=.876f/Sqrt(r);
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i];p.x*=scale;p.z*=scale;points[i]=p;
            }
            var m=new Mesh{name=shape.ToString()};
            if(points.Count>=65535)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(points);m.SetColors(tone);m.SetTriangles(faces,0);m.RecalculateNormals();
            if(uv!=null)m.SetUVs(0,uv);
            return m;
        }
    }
}
