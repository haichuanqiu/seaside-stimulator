using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
{
    public static class BezierPathSlice
    {
        public static List<float> Times(float from, float to, int spans)
        {
            from *= spans;
            to *= spans;
            var times = new List<float> { from };
            for (int i = 1; i < spans; i++)
                if (i > from + .00001f && i < to - .00001f) times.Add(i);
            times.Add(to);
            return times;
        }

        public static BoardwalkNode Slice(BoardwalkNode source, List<Vector3> knots, Vector2 range, out List<float> times)
        {
            int spans = knots.Count-1;
            times = Times(range.x,range.y,spans);
            var piece = (BoardwalkNode)source.Copy();
            piece.id = Guid.NewGuid().ToString("N");
            var points = new List<BoardwalkPointData>();
            foreach (float time in times)
            {
                int index = Mathf.RoundToInt(time);
                points.Add(Mathf.Abs(index - time) < .00001f ? source.points[index].Copy() :
                    BoardwalkPointData.Free(BezierPath.Evaluate(knots, time / spans)));
            }
            for (int i = 0; i < times.Count - 1; i++)
            {
                int k = Mathf.FloorToInt((times[i] + times[i+1]) * .5f);
                var a = knots[k];
                var d = knots[k+1];
                var b = a + (source.points[k].outgoing ?? (d - knots[Mathf.Max(0,k-1)]) / 6f);
                var c = d + (source.points[k+1].incoming ?? (a - knots[Mathf.Min(spans,k+2)]) / 6f);
                // A restricted cubic has endpoint handles equal to its derivatives times the interval / 3.
                Vector3 Handle(float u) => (1-u)*(1-u)*(b-a) + 2*(1-u)*u*(c-b) + u*u*(d-c);
                float length = times[i+1] - times[i];
                points[i].outgoing = length * Handle(times[i]-k);
                points[i+1].incoming = -length * Handle(times[i+1]-k);
            }
            piece.points = points;
            return piece;
        }
    }
}
