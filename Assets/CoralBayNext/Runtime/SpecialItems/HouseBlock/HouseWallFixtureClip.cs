using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Runtime-only clipping of wall fixtures against other rooms on the host's floor.
    [RequireComponent(typeof(RuntimeNegativeSpace))]
    [DefaultExecutionOrder(300)]
    public sealed class HouseWallFixtureClip : MonoBehaviour
    {
        sealed class Part { public MeshFilter filter; public Mesh original,generated; public Collider originalCollider; public bool colliderEnabled; public MeshCollider clippedCollider; }
        readonly List<Part> parts=new List<Part>();
        readonly List<HouseBlockView> rooms=new List<HouseBlockView>();
        RuntimeNegativeSpace source;
        int signature; bool initialized;
        void Awake(){source=GetComponent<RuntimeNegativeSpace>();}
        void Capture()
        {
            if(initialized)return;initialized=true;
            foreach(var f in GetComponentsInChildren<MeshFilter>(true))if(f.sharedMesh)
            {
                var collider=f.GetComponents<Collider>().FirstOrDefault(c=>!c.isTrigger);
                parts.Add(new Part{filter=f,original=f.sharedMesh,originalCollider=collider,colliderEnabled=collider&&collider.enabled});
            }
        }
        void LateUpdate()
        {
            if(!source)return;
            var host=source.Target?source.Target.GetComponentInParent<HouseBlockView>():null;
            HouseRoomQuery.GetOtherRooms(host,rooms);
            int hash=17;unchecked{hash=hash*31+(host?host.GetInstanceID():0);hash=hash*31+transform.localToWorldMatrix.GetHashCode();foreach(var room in rooms){hash=hash*31+room.GetInstanceID();hash=hash*31+room.transform.localToWorldMatrix.GetHashCode();}foreach(var part in parts)if(part.filter)hash=hash*31+part.filter.transform.localToWorldMatrix.GetHashCode();}
            if(initialized&&hash==signature)return;Capture();
            // Capture changes the list used in the signature; include it now.
            unchecked{hash=17;hash=hash*31+(host?host.GetInstanceID():0);hash=hash*31+transform.localToWorldMatrix.GetHashCode();foreach(var room in rooms){hash=hash*31+room.GetInstanceID();hash=hash*31+room.transform.localToWorldMatrix.GetHashCode();}foreach(var part in parts)if(part.filter)hash=hash*31+part.filter.transform.localToWorldMatrix.GetHashCode();}signature=hash;
            foreach(var part in parts)
            {
                if(!part.filter||!part.original)continue;Mesh mesh=null;
                foreach(var room in rooms)
                {
                    var matrix=room.transform.worldToLocalMatrix*part.filter.transform.localToWorldMatrix;
                    var bounds=part.original.bounds;var roomBounds=new Bounds();bool first=true;
                    for(int i=0;i<8;i++){var v=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));v=matrix.MultiplyPoint3x4(v);if(first){roomBounds=new Bounds(v,Vector3.zero);first=false;}else roomBounds.Encapsulate(v);}
                    var min=new Vector3(-room.width*.5f+.005f,room.wallBase-.001f,-room.depth*.5f+.005f);var max=new Vector3(room.width*.5f-.005f,room.wallBase+room.wallHeight+.001f,room.depth*.5f-.005f);
                    if(!roomBounds.Intersects(new Bounds((min+max)*.5f,max-min)))continue;
                    var next=RoomSolidClip.Cut(mesh?mesh:part.original,matrix,new List<RoomClipBox>{new RoomClipBox{origin=min,size=max-min}},false);
                    if(mesh)Destroy(mesh);mesh=next;
                }
                part.filter.sharedMesh=mesh?mesh:part.original;if(part.generated)Destroy(part.generated);part.generated=mesh;
                if(part.originalCollider)
                {
                    part.originalCollider.enabled=mesh?false:part.colliderEnabled;
                    if(mesh){if(!part.clippedCollider)part.clippedCollider=part.filter.gameObject.AddComponent<MeshCollider>();part.clippedCollider.sharedMesh=null;part.clippedCollider.enabled=mesh.vertexCount>0&&part.colliderEnabled;if(part.clippedCollider.enabled)part.clippedCollider.sharedMesh=mesh;}
                    else if(part.clippedCollider){part.clippedCollider.sharedMesh=null;part.clippedCollider.enabled=false;}
                }
            }
        }
        void OnDestroy(){foreach(var part in parts)if(part.generated)Destroy(part.generated);}
    }
}
