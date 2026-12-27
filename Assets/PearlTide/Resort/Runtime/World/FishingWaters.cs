using System;
using UnityEngine;

namespace PearlResort
{
    // Fish habitats are sectors around the island. Shore samples drive both map and navigation.
    internal sealed class FishingWaters
    {
        public static readonly string[] Names = { "隆头鹦嘴鱼", "红尾蝶鱼", "狮子鱼" };
        public static readonly string[] Places = { "无人岛", "鲸跃海沟", "金枪鱼湾" };
        public static readonly string[] Shows = { "sunset", "whale", "tuna" };
        internal const float HomeRange=250, IslandRange=840, OuterRange=1450;
        internal static float Range(int level)=>level>=5?OuterRange:level>=3?IslandRange:HomeRange;
        internal static int Unlock(int site)=>site==0?3:5;
        internal static bool Open(int level,int site)=>site>=0 && site<Places.Length && level>=Unlock(site);
        internal float Reach=>Range(game.data.Level);
        internal bool Contains(Vector3 point)
        {
            var d=point-center;
            return d.x*d.x+d.z*d.z<=Reach*Reach;
        }
        float nextHint;
        internal bool CanMove(Vector3 from,Vector3 next,bool hint=true)
        {
            if(Contains(next) || IslandPlay.Distance(next,center)<IslandPlay.Distance(from,center))return true;
            if(hint && Time.unscaledTime>=nextHint)
            {
                nextHint=Time.unscaledTime+6;
                game.ShoreUIFeature.Toast(game.data.Level<3?"海域边界 · 3 级开通无人岛航线":
                    game.data.Level<5?"海域边界 · 5 级开放远洋":"已到海图边界");
            }
            return false;
        }
        internal Vector3 Port
        {
            get
            {
                var p=game.data.facilities.Host(Kind.Pier)?.position??center;
                p.y=0;
                var delta=p-center;
                return p+(delta.sqrMagnitude>.1f?delta.normalized:Vector3.forward)*9;
            }
        }
        internal bool Away=>IslandPlay.Distance(game.actor.position,center)>HomeRange;
        internal SeaCourse Course(Vector3 start,Vector3 end)=>new SeaCourse(center,start,end,Radius);
        internal readonly Vector3 center;
        readonly IslandPlay game;
        internal readonly Vector3[] shore = new Vector3[48];
        internal readonly Vector3[] stops = new Vector3[3];
        internal Vector3? Coast {get;private set;}
        internal float Radius { get; private set; }
        public FishingWaters(IslandPlay game, Vector3 origin)
        {
            this.game = game;
            center = new Vector3(origin.x, 0, origin.z);
        }

        public int Species(Vector3 point)
        {
            var delta = point - center;
            return Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(delta.x,delta.z) * Mathf.Rad2Deg + 60, 360) / 120) % 3;
        }

        public static Vector3 Heading(float angle) => Quaternion.Euler(0, angle, 0) * Vector3.forward;

        public void Survey()
        {
            if (Radius > 0) return;
            float reach = 0;
            for (int i=0; i<shore.Length; i++)
            {
                var dir = Heading(i * 7.5f);
                float last = 0;
                for (int r=0; r<=180; r+=4)
                    if (game.ShoreWorldFeature.Ground(center + dir*r) > -.15f) last = r;
                shore[i] = center + dir * last;
                reach = Mathf.Max(last, reach);
            }
            Radius = Mathf.Max(42, reach + 28);
            stops[0]=center+Heading(48)*704;
            stops[1]=center+Heading(284)*1180;
            stops[2]=center+Heading(155)*1260;
            if(!game.land)return;
            foreach(var patch in game.land.GetComponentsInChildren<ShorePatch>())
            {
                if(!patch.anchorage)continue;
                Coast=patch.transform.position;
                stops[0]=patch.anchorage.position;
                break;
            }
        }

        public int StockCount=>ArraySum(game.data.season.schoolStock);
        static int ArraySum(int[] stock)=>stock[0]+stock[1]+stock[2];

        public bool Assemble(int species)
        {
            var data=game.data;
            if(species<0 || species>=Names.Length || data.creative || data.Level<3 || StockCount>=12 ||
                data.fish<3 || data.season.catchByKind[species]<3)return false;
            data.season.catchByKind[species]-=3;
            data.fish-=3;
            data.season.schoolStock[species]++;
            game.Save();
            return true;
        }
    }
}
