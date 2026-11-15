using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Derived room intersections are combined with ordinary negative-space cuts and never serialized.
    [DefaultExecutionOrder(200)]
    public sealed class HouseRoomConnectivity : MonoBehaviour
    {
        HouseBlockView block;
        readonly List<HouseBlockView> rooms=new List<HouseBlockView>();
        int previousHash;
        bool initialized;
        const double Precision=100000;
        void Awake(){block=GetComponent<HouseBlockView>();}
        void LateUpdate()
        {
            if(!block)return;
            HouseRoomQuery.GetOtherRooms(block,rooms);
            unchecked
            {
                int hash=17;hash=hash*31+transform.localToWorldMatrix.GetHashCode();hash=hash*31+block.floorIndex;
                foreach(var room in rooms)if(room){hash=hash*31+room.GetInstanceID();hash=hash*31+room.transform.localToWorldMatrix.GetHashCode();hash=hash*31+room.floorIndex;}
                if(initialized&&hash==previousHash)return;previousHash=hash;initialized=true;
            }
            foreach(var surface in GetComponentsInChildren<RuntimeCutSurface>(true))
            {
                var part=surface.GetComponent<HouseVisualPart>();if(!part||part.kind!=HouseVisualPartKind.Wall)continue;
                var box=surface.GetComponent<BoxCollider>();if(!box)continue;
                var min=box.center-box.size*.5f;var max=box.center+box.size*.5f;var axis=surface.axis;
                if(axis!=CutAxis.X&&axis!=CutAxis.Z)continue;
                float plane=axis==CutAxis.X?box.center.x:box.center.z;
                var polygon=new List<Vector3>();
                if(axis==CutAxis.X){polygon.Add(new Vector3(plane,min.y,min.z));polygon.Add(new Vector3(plane,max.y,min.z));polygon.Add(new Vector3(plane,max.y,max.z));polygon.Add(new Vector3(plane,min.y,max.z));}
                else{polygon.Add(new Vector3(min.x,min.y,plane));polygon.Add(new Vector3(max.x,min.y,plane));polygon.Add(new Vector3(max.x,max.y,plane));polygon.Add(new Vector3(min.x,max.y,plane));}
                var paths=new Paths64();
                foreach(var other in rooms)
                {
                    if(!other)continue;
                    var matrix=other.transform.worldToLocalMatrix*surface.transform.localToWorldMatrix;
                    var clipped=new List<Vector3>(polygon);
                    // An inset prevents merely touching exterior faces from cutting each other.
                    var lo=new Vector3(-other.width*.5f+.005f,other.wallBase-.001f,-other.depth*.5f+.005f);
                    var hi=new Vector3(other.width*.5f-.005f,other.wallBase+other.wallHeight+.001f,other.depth*.5f-.005f);                    for(int a=0;a<3&&clipped.Count>=3;a++){clipped=Clip(clipped,matrix,a,lo[a],true);clipped=Clip(clipped,matrix,a,hi[a],false);}
                    if(clipped.Count<3)continue;var path=new Path64();foreach(var p in clipped){double u=axis==CutAxis.X?p.y:p.x;double v=axis==CutAxis.X?p.z:p.y;path.Add(new Point64((long)Math.Round(u*Precision),(long)Math.Round(v*Precision)));}
                    if(Math.Abs(Clipper.Area(path))<1)continue;if(Clipper.Area(path)<0)path.Reverse();paths.Add(path);
                }
                surface.SetRoomCuts(paths);
            }
        }
        static List<Vector3> Clip(List<Vector3> points,Matrix4x4 toRoom,int axis,float edge,bool minimum)
        {
            var result=new List<Vector3>();if(points.Count==0)return result;
            for(int i=0;i<points.Count;i++)
            {
                var a=points[i];var b=points[(i+1)%points.Count];float da=(toRoom.MultiplyPoint3x4(a)[axis]-edge)*(minimum?1:-1),db=(toRoom.MultiplyPoint3x4(b)[axis]-edge)*(minimum?1:-1);
                bool insideA=da>=0,insideB=db>=0;if(insideA)result.Add(a);if(insideA!=insideB)result.Add(Vector3.LerpUnclamped(a,b,da/(da-db)));
            }
            return result;
        }
    }
}
