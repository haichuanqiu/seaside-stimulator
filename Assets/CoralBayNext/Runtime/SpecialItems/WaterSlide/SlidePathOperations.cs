using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    public static class SlidePathOperations
    {
        public static void AddLanding(BuildingDocument doc,BezierStairNode slide)
        {
            var top=slide.path.GetControlPoints()[0];
            var landing=new BoardwalkNode{id=Guid.NewGuid().ToString("N"),parentId=slide.parentId,definitionId="boardwalk-open"};
            landing.transform.position=slide.transform.position+top+new Vector3(-1,.27f-BoardwalkViewCurrent.DeckHeight,0);
            landing.PathAdjustment=2;
            landing.points.Clear();
            landing.points.Add(BoardwalkPointData.Free(Vector3.back));
            landing.points.Add(BoardwalkPointData.Free(Vector3.forward));
            doc.nodes.Add(landing);
            var stairs=new BezierStairNode{id=Guid.NewGuid().ToString("N"),parentId=slide.parentId};
            stairs.transform.position=slide.transform.position+Vector3.left*5;
            Vector3 end=landing.transform.position+Vector3.left-stairs.transform.position;
            stairs.path.SetControlPoints(new[]{Vector3.zero,end/3,end*2/3,end});
            slide.startAnchor=new StairEdgeAnchor{hostId=landing.id,edgeKey="right",t=.5f,heightOffset=-.27f};
            stairs.endAnchor=new StairEdgeAnchor{hostId=landing.id,edgeKey="left",t=.5f};
            doc.nodes.Add(stairs);
        }
    }
}