using System;
using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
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
            => Edit(document,id,index,resolve,path=>{
                path.points[index].position=position;
                path.points[index].target=binding?.Copy();
            });

        // Socket edits move the host rather than writing the knot. Sample on either
        // side of that edit, including any change in the socket's tangent.
        internal static void Edit(BuildingDocument document,string id,int index,Func<BuildingDocument,PathAnchorResolver> resolve,Action<BoardwalkNode> change)
        {
            var path=(BoardwalkNode)document.Require(id);
            bool endpoint=index==0||index==path.points.Count-1;
            bool fromEnd=index==0;
            var references=new List<PathAnchorReference>();var distances=new List<float>();
            BoardwalkArcTable oldTable = null;
            List<Vector3> before=null;
            if(endpoint)
            {
                foreach(var node in document.nodes)if(node is BoardwalkNode other)foreach(var point in other.points)
                {
                    var target=point.target;if(target==null||target.targetId!=id||target.anchor!="edge")continue;
                    int segment=path.points.FindIndex(p=>p.id==target.pointId);
                    if(segment<0)continue;
                    before ??= resolve(document).LocalPoints(path);
                    oldTable ??= new BoardwalkArcTable(before);
                    float distance=oldTable.Distance((segment+target.t)/(path.points.Count-1));
                    references.Add(target);distances.Add(fromEnd?oldTable.Length-distance:distance);
                }
            }
            change(path);
            if(references.Count==0)return;
            var after=resolve(document).LocalPoints(path);
            var table=new BoardwalkArcTable(after);
            for(int i=0;i<references.Count;i++)
            {
                float t=table.Parameter(fromEnd?table.Length-distances[i]:distances[i])*(path.points.Count-1);
                var target=references[i];
                if(!path.IsRailing && target.side!=0)
                {
                    int oldSegment=path.points.FindIndex(p=>p.id==target.pointId);
                    float halfWidth=target.side*path.width*.5f;
                    var prior=Edge(before,oldSegment+target.t,halfWidth);
                    t=NearestOnSpan(after,oldSegment,halfWidth,prior,t);
                }
                int segment=Mathf.Min(path.points.Count-2,Mathf.FloorToInt(t));
                target.pointId=path.points[segment].id;target.endPointId=path.points[segment+1].id;target.t=t-segment;
            }
        }

        static Vector3 Edge(List<Vector3> knots,float station,float side)
        {
            float u=station/(knots.Count-1);
            var tangent=BezierPath.FlatDirection(knots,u);
            var p=PathAnchorResolver.EvaluatePoints(knots,u)+Vector3.Cross(Vector3.up,tangent.normalized)*side;
            p.y=0; // Grade changes must not pull a junction along the deck.
            return p;
        }

        // Arc length is a good seed on straight extensions. On bends, project
        // onto the same side of the original span, never across a hairpin.
        static float NearestOnSpan(List<Vector3> knots,int span,float side,Vector3 prior,float seed)
        {
            float Error(float t)=>(Edge(knots,t,side)-prior).sqrMagnitude;
            float best=Mathf.Clamp(seed,span,span+1);
            float error=Error(best);
            if(error<1e-8f)return best;
            const int steps=32;
            void Consider(float t)
            {
                float d=Error(t);
                if(d<error){best=t;error=d;}
            }
            for(int i=0;i<=steps;i++)Consider(span+i/(float)steps);
            for(float step=.5f/steps;step>1e-7f;step*=.5f)
            {
                float middle=best;
                Consider(Mathf.Max(span,middle-step));
                Consider(Mathf.Min(span+1,middle+step));
            }
            return best;
        }
    }
}
