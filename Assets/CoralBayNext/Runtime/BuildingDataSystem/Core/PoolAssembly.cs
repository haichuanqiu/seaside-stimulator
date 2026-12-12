using System;
using System.Linq;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
{
    public static class PoolAssembly
    {
        public const string Set = "private-pool", Basin = "pool-basin", Ladder = "pool-ladder";
        public static readonly Vector3 LadderFoot = new(0,-1.52f,-.57f);
        public const float Floor = -.975f, Rim = .6f, DefaultWaterLevel = .54f;
        public const float CopingWidth=.25f;

        public static void Fit(ItemNode basin,ItemNode ladder) => Fit(basin,ladder,false);

        static void Fit(ItemNode basin,ItemNode ladder,bool legacyWidth)
        {
            var outline=basin.platformOutline;
            Vector2 Edge(float t)
            {
                if(outline==null)return new Vector2(.5f,t-.5f);
                int side=outline.OccupiedSide(1);
                float u=t*outline.sides[side].Count;
                int span=Mathf.Min((int)u,outline.sides[side].Count-1);
                return outline.Evaluate(side,span,u-span);
            }
            var size=new Vector2(6f*basin.dimensions.x,4.5f*basin.dimensions.z);
            var tangent=Vector2.Scale(Edge(.501f)-Edge(.499f),size).normalized;
            var outward=new Vector2(tangent.y,-tangent.x);
            var pose=basin.transform;
            float rimWidth=legacyWidth
                ? CopingWidth*Vector2.Scale(outward,new Vector2(basin.dimensions.x,basin.dimensions.z)).magnitude
                : CopingWidth/pose.scale;
            float lipInset=rimWidth-Mathf.Min(.13f/ (legacyWidth?1f:pose.scale),rimWidth*.52f);
            var lip=Vector2.Scale(Edge(.5f),size)-outward*lipInset;
            ladder.transform.position=pose.position+Quaternion.Euler(0,pose.yaw,0)*
                new Vector3(lip.x,.6f*basin.dimensions.y+.015f,lip.y)*pose.scale;
            ladder.transform.yaw=Mathf.Repeat(pose.yaw+Mathf.Atan2(outward.x,outward.y)*Mathf.Rad2Deg,360f);
            ladder.transform.scale=pose.scale;
            ladder.ladderLanding=Vector3.zero;
            ladder.ladderStart=new Vector3(0,LadderFoot.y*basin.dimensions.y,LadderFoot.z);
        }

        public static void Split(BuildingDocument doc,ItemNode pool,string ladderId)
        {
            pool.itemId=Basin;
            var ladder=new ItemNode{id=ladderId,parentId=pool.id,itemId=Ladder};
            Fit(pool,ladder);
            doc.nodes.Add(ladder);
        }

        public static void EditBasin(BuildingDocument doc,ItemNode basin,Action edit)
        {
            var original=new ItemNode();
            Fit(basin,original);
            var legacy=new ItemNode();
            Fit(basin,legacy,true);
            var fitted=doc.Children(basin.id).OfType<ItemNode>().Where(n=>n.itemId==Ladder &&
                (Vector3.Distance(n.transform.position,original.transform.position)<.005f ||
                Vector3.Distance(n.transform.position,legacy.transform.position)<.005f) &&
                Mathf.Abs(Mathf.DeltaAngle(n.transform.yaw,original.transform.yaw))<.1f &&
                Mathf.Approximately(n.transform.scale,original.transform.scale) &&
                n.ladderStart==original.ladderStart && n.ladderLanding==original.ladderLanding).ToArray();
            edit();
            foreach(var ladder in fitted)Fit(basin,ladder);
        }

    }
}
