using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation.BuildingGeometry;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class BalconyEdgeProvider : CurveEdgeProvider
    {
        internal static Vector3 Corner(HouseBlockNode block,HouseBlockDefinition type,int corner)
        {
            var size=block.dimensions*block.transform.scale;
            var rotation=Quaternion.Euler(0,block.transform.yaw,0);
            var center=block.transform.position+Vector3.up*((type.wallBase+type.wallHeight)*size.y);
            return BuildingPartSolver.BalconyCorner(center,rotation*Vector3.right,rotation*Vector3.forward,
                type.width*size.x,type.depth*size.z,block.frontEave*size.z,BuildingPartSolver.DefaultWallThickness,corner);
        }

        public override IEnumerable<SnapCurveEdge> Edges(BuildingDocument document,BuildingNode host,BuildingDefinition hostType,PathAnchorResolver resolver)
        {
            if(host is HouseBlockNode block && hostType is HouseBlockDefinition type)
                foreach(var edge in Sides(block,type))yield return edge;
        }

        static IEnumerable<SnapCurveEdge> Sides(HouseBlockNode block,HouseBlockDefinition type)
        {
            for(int side=0;side<4;side++)yield return new Edge(block,type,side);
        }

        // Read older corner-bound rails once. Keep knot IDs so branches survive the conversion.
        internal static bool RestoreCornerBindings(BuildingDocument doc,PathAnchorResolver resolver,System.Func<string,BuildingDefinition> definition)
        {
            bool changed=false;
            foreach(var rail in doc.nodes.OfType<BoardwalkNode>().Where(n=>n.IsRailing))
            {
                if(!rail.points.Any(p=>p.target?.anchor==HouseBlockNode.BalconyCorner))continue;
                var points=resolver.LocalPoints(rail);
                var first=rail.points[0].target;
                if(rail.points.Count==2 && first?.anchor==HouseBlockNode.BalconyCorner &&
                    doc.Find(first.targetId) is HouseBlockNode host && int.TryParse(first.pointId,out int side) &&
                    rail.points[1].target?.targetId==host.id && rail.points[1].target.anchor==HouseBlockNode.BalconyCorner &&
                    rail.points[1].target.pointId==((side+1)%4).ToString() &&
                    rail.points.All(p=>p.target.offset==Vector3.zero && !p.incoming.HasValue && !p.outgoing.HasValue))
                {
                    var edge=Sides(host,resolver.BlockDefinition(host)).ElementAt(side);
                    var fitted=edge.Fit(definition(rail.definitionId),host.id,host.id,new Vector2(0,1));
                    fitted.points[0].id=rail.points[0].id;
                    fitted.points[1].id=rail.points[1].id;
                    fitted.PathAdjustment=rail.PathAdjustment;
                    rail.curve=fitted.curve;
                    rail.transform=fitted.transform;
                }
                else
                    for(int i=0;i<rail.points.Count;i++)
                        if(rail.points[i].target?.anchor==HouseBlockNode.BalconyCorner)
                        {
                            rail.points[i].position=points[i];
                            rail.points[i].target=null;
                        }
                changed=true;
            }
            return changed;
        }

        sealed class Edge : SnapCurveEdge
        {
            readonly HouseBlockNode block;
            readonly int side;
            readonly Vector3 start,end;
            internal Edge(HouseBlockNode block,HouseBlockDefinition type,int side)
            {
                this.block=block;this.side=side;
                start=Corner(block,type,side);end=Corner(block,type,(side+1)%4);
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
