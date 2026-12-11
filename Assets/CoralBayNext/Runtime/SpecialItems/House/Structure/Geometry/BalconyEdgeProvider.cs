using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation.BuildingGeometry;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BalconyEdgeProvider : CurveEdgeProvider
    {
        static Vector3[] Perimeter(HouseBlockNode block,HouseBlockDefinition type)
        {
            var scale=block.dimensions*block.transform.scale;
            var walls=HousePlanGeometry.Scale(block.footprint ?? HouseFootprint.Rectangle,type.width*scale.x,type.depth*scale.z);
            var deck=HousePlanGeometry.Expand(walls,BuildingPartSolver.DefaultWallThickness,block.frontEave*scale.z,block.backEave*scale.z,left:block.leftExtension*scale.x,right:block.rightExtension*scale.x);
            var rotation=Quaternion.Euler(0,block.transform.yaw,0);
            var center=block.transform.position+Vector3.up*((type.wallBase+type.wallHeight)*scale.y+.1f);
            // Rail station zero starts at the back-left corner and travels clockwise.
            var result=new Vector3[deck.Length];
            for(int i=0;i<deck.Length;i++)
            {
                var p=deck[(deck.Length-i)%deck.Length];
                result[i]=center+rotation*new Vector3(p.x,0,p.y);
            }
            return result;
        }

        public override IEnumerable<SnapCurveEdge> Edges(BuildingDocument document,BuildingNode host,BuildingDefinition hostType,PathAnchorResolver resolver)
        {
            if(host is HouseBlockNode block && hostType is HouseBlockDefinition type)
                foreach(var edge in Sides(block,type))yield return edge;
        }

        static IEnumerable<SnapCurveEdge> Sides(HouseBlockNode block,HouseBlockDefinition type)
        {
            var ring=Perimeter(block,type);
            for(int side=0;side<ring.Length;side++)yield return new Edge(block,ring,side);
        }

        internal void RemapEdges(BuildingDocument doc,HouseBlockNode previous,HouseBlockNode current,HouseBlockDefinition type)
        {
            var old=Sides(previous,type).ToArray();
            var edges=Sides(current,type).ToArray();
            // Match unchanged endpoints first, then the closest directed segments.
            var pairs=from a in old from b in edges
                      orderby (a.WorldPoint(0)-b.WorldPoint(0)).sqrMagnitude+(a.WorldPoint(1)-b.WorldPoint(1)).sqrMagnitude
                      select (a,b);
            var map=new Dictionary<string,string>();var used=new HashSet<string>();
            foreach(var (a,b) in pairs)
                if(!map.ContainsKey(a.Key) && used.Add(b.Key))map[a.Key]=b.Key;

            foreach(var stair in doc.nodes.OfType<BezierStairNode>())
                foreach(var anchor in new[]{stair.startAnchor,stair.endAnchor})
                {
                    if(anchor?.hostId!=current.id)continue;
                    var source=old.FirstOrDefault(e=>e.Key==anchor.edgeKey);
                    if(source==null)continue;
                    var point=source.WorldPoint(anchor.t);
                    float nearest=float.PositiveInfinity;
                    foreach(var edge in edges)
                    {
                        var start=edge.WorldPoint(0);var d=edge.WorldPoint(1)-start;
                        float t=Mathf.Clamp01(Vector3.Dot(point-start,d)/d.sqrMagnitude);
                        float gap=(edge.WorldPoint(t)-point).sqrMagnitude;
                        if(gap>=nearest)continue;
                        nearest=gap;anchor.edgeKey=edge.Key;anchor.t=t;
                    }
                }
            var occupied=new HashSet<string>();
            foreach(var rail in doc.nodes.OfType<BoardwalkNode>())
            {
                if(rail.curve is not OffsetBezierPath {fittedToEdge:true} fit || fit.edgeHostId!=current.id)continue;
                occupied.Add(fit.edgeKey);
                fit.edgeKey=map.TryGetValue(fit.edgeKey,out var key)?key:"removed";
            }
            if(!type.defaultBalconyRail || occupied.Count==0)return;
            foreach(var edge in RailingEdges(doc,current,type,null))
            {
                if(used.Contains(edge.Key))continue;
                var mid=edge.WorldPoint(.5f);
                var nearest=old.OrderBy(e=>{
                    var start=e.WorldPoint(0);var d=e.WorldPoint(1)-start;
                    return (mid-start-d*Mathf.Clamp01(Vector3.Dot(mid-start,d)/d.sqrMagnitude)).sqrMagnitude;
                }).First();
                if(occupied.Contains(nearest.Key))
                    foreach(var range in edge.RailingRanges)doc.nodes.Add(edge.Fit(type.defaultBalconyRail,current.id,current.id,range));
            }
        }

        sealed class Edge : SnapCurveEdge
        {
            readonly HouseBlockNode block;
            readonly int side;
            readonly Vector3 start,end;
            internal Edge(HouseBlockNode block,Vector3[] perimeter,int side)
            {
                this.block=block;this.side=side;
                start=perimeter[side];end=perimeter[(side+1)%perimeter.Length];
            }
            public override string Key=>side.ToString();
            public override int SpanCount=>1;
            public override NodeTransform Frame=>block.transform;
            public override Vector3 WorldPoint(float t)=>Vector3.Lerp(start,end,t);
            protected override List<BoardwalkPointData> CreateGuide()
            {
                var rotation=Quaternion.Inverse(Quaternion.Euler(0,Frame.yaw,0));
                Vector3 Local(Vector3 p)=>rotation*(p-Frame.position)/Frame.scale;
                return new(){BoardwalkPointData.Free(Local(start)),BoardwalkPointData.Free(Local(end))};
            }
        }
    }
}
