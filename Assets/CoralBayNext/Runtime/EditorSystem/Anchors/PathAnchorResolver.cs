using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Resolves references for presentation; it never modifies the saved points.
    public sealed class PathAnchorResolver
    {
        public struct Anchor {public Vector3 position,direction;public string startId,endId;public float t;public int side;}
        readonly BuildingDocument document;readonly Func<string,string,Transform> sockets;
        public PathAnchorResolver(BuildingDocument document,Func<string,string,Transform> sockets){this.document=document;this.sockets=sockets;}
        public List<Vector3> LocalPoints(BoardwalkNode node)
        {
            var result=new List<Vector3>();var active=new HashSet<string>();for(int i=0;i<node.points.Count;i++)result.Add(ToLocal(node,ResolvePoint(node,i,active)));return result;
        }
        static Vector3 ToWorld(BoardwalkNode n,Vector3 p)=>n.transform.position+Quaternion.Euler(0,n.transform.yaw,0)*(p*n.transform.scale);
        static Vector3 ToLocal(BoardwalkNode n,Vector3 p)=>Quaternion.Inverse(Quaternion.Euler(0,n.transform.yaw,0))*(p-n.transform.position)/n.transform.scale;
        Vector3 ResolvePoint(BoardwalkNode owner,int index,HashSet<string> active)
        {
            var point=owner.points[index];string key=owner.id+":"+point.id;if(!active.Add(key))throw new InvalidOperationException("锚点循环引用。");
            try
            {
                var target=point.target;if(target==null)return ToWorld(owner,point.position);
                if(target.anchor=="socket"){var socket=sockets?.Invoke(target.targetId,target.pointId);if(!socket)throw new InvalidOperationException("目标插槽不存在："+target.pointId);return socket.TransformPoint(target.offset)-Vector3.up*(BoardwalkViewCurrent.DeckHeight*owner.transform.scale);}
                var other=document.Require(target.targetId) as BoardwalkNode;if(other==null)throw new InvalidOperationException("锚点目标不是栈道。");
                int i=other.points.FindIndex(p=>p.id==target.pointId);if(i<0)throw new InvalidOperationException("目标控制点不存在。");
                Vector3 resolved;
                if(target.anchor=="point")resolved=ResolvePoint(other,i,active);
                else if(target.anchor=="edge")
                {
                    int j=other.points.FindIndex(p=>p.id==target.endPointId);if(j!=i+1)throw new InvalidOperationException("目标路径段不存在。");
                    var a=ToLocal(other,ResolvePoint(other,Mathf.Max(0,i-1),active));var b=ToLocal(other,ResolvePoint(other,i,active));var c=ToLocal(other,ResolvePoint(other,j,active));var d=ToLocal(other,ResolvePoint(other,Mathf.Min(other.points.Count-1,j+1),active));
                    float t=target.t;var pointLocal=Catmull(a,b,c,d,t);var tangent=Catmull(a,b,c,d,Mathf.Min(1,t+.001f))-Catmull(a,b,c,d,Mathf.Max(0,t-.001f));tangent.y=0;if(tangent.sqrMagnitude<.00001f)tangent=Vector3.forward;
                    resolved=ToWorld(other,pointLocal+Vector3.Cross(Vector3.up,tangent.normalized)*(target.side*other.width*.5f));
                }
                else throw new InvalidOperationException("未知锚点类型："+target.anchor);
                return resolved+Quaternion.Euler(0,other.transform.yaw,0)*(target.offset*other.transform.scale);
            }
            finally{active.Remove(key);}
        }
        static Vector3 Catmull(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t){float t2=t*t,t3=t2*t;return (2*b+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*t3)*.5f;}
        public Vector3 Evaluate(BoardwalkNode node,float t)
        {
            return EvaluatePoints(LocalPoints(node),t);
        }
        public static Vector3 EvaluatePoints(IReadOnlyList<Vector3> p,float t){float scaled=Mathf.Clamp01(t)*(p.Count-1);int i=Mathf.Min(p.Count-2,Mathf.FloorToInt(scaled));return Catmull(p[Mathf.Max(0,i-1)],p[i],p[i+1],p[Mathf.Min(p.Count-1,i+2)],scaled-i);}
        public Anchor At(BoardwalkNode node,int segment,float t,int side)
            => At(node, LocalPoints(node), segment, t, side);

        static Anchor At(BoardwalkNode node, IReadOnlyList<Vector3> points, int segment, float t, int side)
        {
            float global=(segment+Mathf.Clamp01(t))/(points.Count-1);
            var tangent=EvaluatePoints(points,Mathf.Min(1,global+.001f))-EvaluatePoints(points,Mathf.Max(0,global-.001f));
            tangent.y=0;
            if(tangent.sqrMagnitude<.00001f)tangent=Vector3.forward;
            var outward=Vector3.Cross(Vector3.up,tangent.normalized)*side;
            var rotation=Quaternion.Euler(0,node.transform.yaw,0);
            return new Anchor{startId=node.points[segment].id,endId=node.points[segment+1].id,t=t,side=side,position=ToWorld(node,EvaluatePoints(points,global)+outward*node.width*.5f),direction=rotation*outward};
        }

        public bool TryPickEdge(BoardwalkNode node, Camera camera, Vector2 pointer, float radius, out Anchor anchor, bool centerline = false)
        {
            anchor = default;
            var points = LocalPoints(node);
            var deck = Vector3.up * (BoardwalkViewCurrent.DeckHeight * node.transform.scale);
            float best = radius * radius;
            bool found = false;
            const int samples = 24;
            for (int segment = 0; segment < points.Count - 1; segment++)
            {
                for (int side = centerline ? 0 : -1; side <= (centerline ? 0 : 1); side += 2)
                {
                    var previous = camera.WorldToScreenPoint(At(node, points, segment, 0f, side).position + deck);
                    for (int i = 1; i <= samples; i++)
                    {
                        var next = camera.WorldToScreenPoint(At(node, points, segment, i / (float)samples, side).position + deck);
                        if (previous.z > 0 && next.z > 0)
                        {
                            Vector2 vector = next - previous;
                            float u = Mathf.Clamp01(Vector2.Dot(pointer - (Vector2)previous, vector) /
                                Mathf.Max(.0001f, vector.sqrMagnitude));
                            float distance = (pointer - ((Vector2)previous + vector * u)).sqrMagnitude;
                            if (distance < best)
                            {
                                best = distance;
                                // Convert the fraction on screen back to a fraction along the world-space edge.
                                float fraction = (u * previous.z) / Mathf.Lerp(next.z, previous.z, u);
                                if (camera.orthographic) fraction = u;
                                anchor = At(node, points, segment, (i - 1 + fraction) / samples, side);
                                found = true;
                            }
                        }
                        previous = next;
                    }
                }
            }
            return found;
        }
    }
}
