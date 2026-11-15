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
        public BoardwalkPointData Copy()=>new BoardwalkPointData{id=id,position=position,target=target?.Copy()};
        public static BoardwalkPointData Free(Vector3 p)=>new BoardwalkPointData{position=p};
    }
    public sealed class BoardwalkNode:SpatialNode
    {
        public string definitionId;
        public float width=1.5f; public bool anchorsFromEnd; public float anchorPhase=.5f;
        public List<BoardwalkPointData> points=new List<BoardwalkPointData>{BoardwalkPointData.Free(Vector3.zero),BoardwalkPointData.Free(new Vector3(0,0,6))};
        public override string Type=>"boardwalk";
        public override BuildingNode Copy()=>new BoardwalkNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy(),width=width,anchorsFromEnd=anchorsFromEnd,anchorPhase=anchorPhase,points=points.Select(p=>p.Copy()).ToList()};
        public void Validate()
        {
            if(points==null||points.Count<2||points.Count>24||!(width>=.8f&&width<=5))throw new InvalidOperationException("栈道需要 2–24 个节点，宽度 0.8–5 米。");
            var ids=new HashSet<string>();foreach(var point in points){if(point==null||string.IsNullOrWhiteSpace(point.id)||!ids.Add(point.id))throw new InvalidOperationException("栈道点 ID 缺失或重复。");if(point.target==null&&!(point.position.sqrMagnitude<1000000))throw new InvalidOperationException("栈道点坐标无效。");if(point.target!=null&&(string.IsNullOrWhiteSpace(point.target.targetId)||string.IsNullOrWhiteSpace(point.target.anchor)||!(point.target.offset.sqrMagnitude<1000000)))throw new InvalidOperationException("栈道点引用无效。");}
        }
    }
}
