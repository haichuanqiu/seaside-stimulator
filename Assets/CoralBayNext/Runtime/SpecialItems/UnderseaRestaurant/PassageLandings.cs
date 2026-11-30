using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class PassageLandings : CurveEdgeProvider
    {
        public Vector3 upper, lower;
        public float clearWidth=3.0624f;
        internal static readonly string[] Keys = { "upper","lower" };
        internal Vector3 Position(ItemNode item,string key) => item.transform.position +
            Quaternion.Euler(0,item.transform.yaw,0) * (Vector3.Scale(key=="upper" ? upper : lower,item.dimensions)*item.transform.scale);
        public override IEnumerable<SnapCurveEdge> Edges(BuildingDocument doc, BuildingNode host, BuildingDefinition type, PathAnchorResolver resolver)
        {
            yield break;
        }
        public override IEnumerable<SnapCurveEdge> AttachmentEdges(BuildingDocument doc, BuildingNode host, BuildingDefinition type, PathAnchorResolver resolver)
        {
            if (host is not ItemNode item) yield break;
            yield return new Landing(item,upper,"upper");
            yield return new Landing(item,lower,"lower");
        }
        sealed class Landing : SnapCurveEdge
        {
            readonly ItemNode item;
            readonly Vector3 local;
            public override string Key { get; }
            public override NodeTransform Frame => item.transform;
            public override int SpanCount => 1;
            public Landing(ItemNode item,Vector3 position,string key)
            {
                this.item=item;
                local=Vector3.Scale(position,item.dimensions);
                Key=key;
            }
            public override Vector3 WorldPoint(float t) => Frame.position + Quaternion.Euler(0,Frame.yaw,0)*(local*Frame.scale);
            protected override List<BoardwalkPointData> CreateGuide() => new() { BoardwalkPointData.Free(local), BoardwalkPointData.Free(local) };
        }
    }
}

