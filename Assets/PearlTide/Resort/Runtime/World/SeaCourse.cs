using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // The chart and the boat sample the same track, including the departure around the main reef.
    internal sealed class SeaCourse
    {
        public readonly List<Vector3> points=new();
        public float Length { get; private set; }

        public SeaCourse(Vector3 origin,Vector3 start,Vector3 end,float reef)
        {
            start.y=end.y=origin.y;
            points.Add(start);
            var a=start-origin;
            var b=end-origin;
            if(a.sqrMagnitude<.01f)a=Vector3.forward;
            if(b.sqrMagnitude<.01f)b=Vector3.forward;
            var chord=end-start;
            float t=Mathf.Clamp01(Vector3.Dot(origin-start,chord)/Mathf.Max(.001f,chord.sqrMagnitude));
            if((start+chord*t-origin).sqrMagnitude<reef*reef)
            {
                float angle=Vector3.SignedAngle(a,b,Vector3.up);
                int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(angle)/10));
                for(int i=0;i<=steps;i++)
                    Add(origin+Quaternion.Euler(0,angle*i/steps,0)*a.normalized*reef);
            }
            Add(end);
        }
        void Add(Vector3 point)
        {
            float step=Vector3.Distance(points[points.Count-1],point);
            if(step<.001f)return;
            Length+=step;
            points.Add(point);
        }
        public Vector3 Sample(float fraction)
        {
            float remaining=Mathf.Clamp01(fraction)*Length;
            for(int i=1;i<points.Count;i++)
            {
                float step=Vector3.Distance(points[i-1],points[i]);
                if(remaining<step)return Vector3.Lerp(points[i-1],points[i],remaining/step);
                remaining-=step;
            }
            return points[points.Count-1];
        }
    }
}
