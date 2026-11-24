using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // World interaction owns a copy of the generated surface path, independent of saved nodes.
    public sealed class WalkSlide : MonoBehaviour
    {
        public float startRadius=.85f,interactionRadius=2.5f,initialSpeed=2,maxSpeed=9;
        readonly List<Vector3> points=new List<Vector3>();
        public void SetPath(IReadOnlyList<Vector3> path){points.Clear();foreach(var p in path)points.Add(p+Vector3.up*.27f);}
        public float PathLength { get { float length=0; for(int i=1;i<points.Count;i++) length+=transform.TransformVector(points[i]-points[i-1]).magnitude; return length; } }
        public bool CanRide(Vector3 world,bool requested)=>points.Count>1&&Vector3.Distance(world,Point(0))<(requested?interactionRadius:startRadius);
        public Vector3 Point(float t){float scaled=Mathf.Clamp01(t)*(points.Count-1);int i=Mathf.Min(points.Count-2,Mathf.FloorToInt(scaled));return transform.TransformPoint(Vector3.Lerp(points[i],points[i+1],scaled-i));}
        public Vector3 Tangent(float t){float a=Mathf.Max(0,t-.001f),b=Mathf.Min(1,t+.001f);return (Point(b)-Point(a))/Mathf.Max(.00001f,b-a);}
    }
}
