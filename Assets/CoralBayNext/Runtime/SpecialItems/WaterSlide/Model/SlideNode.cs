using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    public sealed class SlideNode:SpatialNode
    {
        public const string Kind = "slide";
        public string definitionId;
        public float width=1.5f;
        public List<Vector3> points=new List<Vector3>{new Vector3(0,3,0),new Vector3(4,2,1),new Vector3(8,.4f,2),new Vector3(12,-1.6f,3)};
        public override string AssetId => definitionId;
        public override string Type => SlideNode.Kind;
        public override BuildingNode Copy()=>new SlideNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy(),width=width,points=points.ToList()};
        public void Validate()
        {
            if(points==null||points.Count<2||points.Count>24||!(width>=1&&width<=3))throw new InvalidOperationException("滑梯需要 2–24 个节点，宽度 1–3 米。");
            for(int i=0;i<points.Count;i++)if(!(points[i].sqrMagnitude<1000000)||i>0&&(Vector3.Distance(points[i],points[i-1])<.2f||points[i].y>points[i-1].y+.1f))throw new InvalidOperationException("滑梯节点间距至少 0.2 米，路径不能向上。");
        }
    }
}
