using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace PearlTide.Model.Buildings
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
        public bool corner;
        // Free boardwalk corners split the incoming and outgoing tangents. The
        // handle must follow the resolved neighbour, including attached sockets.
        public Vector3? HandleToward(Vector3 delta,bool forward)=>corner ? delta/3f : forward ? outgoing : incoming;
        public int rightAngleTurn;
        public bool heightPinned;
        public BoardwalkPointData Copy()=>new BoardwalkPointData{id=id,position=position,target=target?.Copy(),incoming=incoming,outgoing=outgoing,corner=corner,rightAngleTurn=rightAngleTurn,heightPinned=heightPinned};
        public static BoardwalkPointData Free(Vector3 p)=>new BoardwalkPointData{position=p};
    }
}
