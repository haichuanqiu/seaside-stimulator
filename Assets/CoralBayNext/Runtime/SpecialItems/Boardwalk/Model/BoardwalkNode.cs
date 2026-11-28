using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    [Serializable] public sealed class PathAnchorReference
    {
        public string targetId,anchor;
        public string pointId,endPointId;
        public float t;
        public int side;
        public Vector3 offset;
        public PathAnchorReference Copy()=>(PathAnchorReference)MemberwiseClone();
    }
    [Serializable] public sealed class BoardwalkPointData
    {
        public string id=Guid.NewGuid().ToString("N");
        public Vector3 position;
        public PathAnchorReference target;
        public Vector3? incoming, outgoing;
        public BoardwalkPointData Copy()=>new BoardwalkPointData{id=id,position=position,target=target?.Copy(),incoming=incoming,outgoing=outgoing};
        public static BoardwalkPointData Free(Vector3 p)=>new BoardwalkPointData{position=p};
    }
    public sealed class BoardwalkNode:SpatialNode
    {
        // Match the coordinate extent supported by the island layout.
        public static bool WithinPathBounds(Vector3 local) => local.sqrMagnitude <= 100000000f;
        public const string RailingId = "railing";
        public BezierPath curve = new RibbonBezierPath();
        public bool IsRailing => curve is OffsetBezierPath;
        public string definitionId;
        public float width => curve.Width;
        public float lateralOffset => curve.Offset;
        public float PathAdjustment { get => curve.Adjustment; set => curve.Adjustment = value; }
        public List<BoardwalkPointData> points { get => curve.Points; set => curve.Points = value; }
        public bool anchorsFromEnd;
        public float anchorPhase = .5f;
        public override string Type=>"boardwalk";
        public override BuildingNode Copy()=>new BoardwalkNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy(),curve=curve.Copy(),anchorsFromEnd=anchorsFromEnd,anchorPhase=anchorPhase};
        public void Validate()
        {

            if(points==null||points.Count<2||points.Count>24||!curve.ValidAdjustment)throw new InvalidOperationException("栈道需要 2–24 个节点，宽度 0.8–5 米。");
            var ids=new HashSet<string>();foreach(var point in points){if(point==null||string.IsNullOrWhiteSpace(point.id)||!ids.Add(point.id))throw new InvalidOperationException("栈道点 ID 缺失或重复。");if(point.target==null&&!WithinPathBounds(point.position))throw new InvalidOperationException("栈道点坐标无效。");if(point.target!=null&&(string.IsNullOrWhiteSpace(point.target.targetId)||string.IsNullOrWhiteSpace(point.target.anchor)||!(point.target.offset.sqrMagnitude<1000000)))throw new InvalidOperationException("栈道点引用无效。");}
        }
    }
}
