using System;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Arc-length coordinates keep existing junctions stationary when an end is extended.
    public sealed class BoardwalkArcTable
    {
        readonly List<float> lengths=new List<float>{0};
        readonly List<float> parameters=new List<float>{0};
        public float Length=>lengths[lengths.Count-1];
        public BoardwalkArcTable(IReadOnlyList<Vector3> points)
        {
            var previous=points[0];float length=0;
            for(int segment=0;segment<points.Count-1;segment++)
            {
                int count=Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(points[segment],points[segment+1])/.1f),32,1024);
                for(int j=1;j<=count;j++)
                {
                    float t=(segment+j/(float)count)/(points.Count-1);
                    var next=PathAnchorResolver.EvaluatePoints(points,t);length+=Vector3.Distance(previous,next);
                    lengths.Add(length);parameters.Add(t);previous=next;
                }
            }
        }
        static float Interpolate(List<float> from,List<float> to,float value)
        {
            int i=from.BinarySearch(value);if(i>=0)return to[i];i=~i;
            if(i==0)return to[0];if(i>=from.Count)return to[to.Count-1];
            return Mathf.Lerp(to[i-1],to[i],Mathf.InverseLerp(from[i-1],from[i],value));
        }
        public float Distance(float t)=>Interpolate(parameters,lengths,t);
        public float Parameter(float distance)=>Interpolate(lengths,parameters,distance);
    }
    public static class BoardwalkAnchorGrowth
    {
        public static void MovePoint(BuildingDocument document,string id,int index,Vector3 position,PathAnchorReference binding,Func<BuildingDocument,PathAnchorResolver> resolve)
        {
            var path=(BoardwalkNode)document.Require(id);
            bool endpoint=index==0||index==path.points.Count-1;
            var oldTable=endpoint?new BoardwalkArcTable(resolve(document).LocalPoints(path)):null;
            bool fromEnd=index==0;
            var references=new List<PathAnchorReference>();var distances=new List<float>();
            if(endpoint)
            {
                if(path.anchorsFromEnd!=fromEnd)
                {
                    float spacing=Mathf.Max(2/path.transform.scale,path.width);
                    path.anchorPhase=Mathf.Repeat(oldTable.Length-spacing*path.anchorPhase,spacing)/spacing;
                    path.anchorsFromEnd=fromEnd;
                }
                foreach(var node in document.nodes)if(node is BoardwalkNode other)foreach(var point in other.points)
                {
                    var target=point.target;if(target==null||target.targetId!=id||target.anchor!="edge")continue;
                    int segment=path.points.FindIndex(p=>p.id==target.pointId);
                    if(segment<0)continue;
                    float distance=oldTable.Distance((segment+target.t)/(path.points.Count-1));
                    references.Add(target);distances.Add(fromEnd?oldTable.Length-distance:distance);
                }
            }
            path.points[index].position=position;path.points[index].target=binding?.Copy();
            if(!endpoint)return;
            var table=new BoardwalkArcTable(resolve(document).LocalPoints(path));
            for(int i=0;i<references.Count;i++)
            {
                float t=table.Parameter(fromEnd?table.Length-distances[i]:distances[i])*(path.points.Count-1);
                int segment=Mathf.Min(path.points.Count-2,Mathf.FloorToInt(t));var target=references[i];
                target.pointId=path.points[segment].id;target.endPointId=path.points[segment+1].id;target.t=t-segment;
            }
        }
    }
}
