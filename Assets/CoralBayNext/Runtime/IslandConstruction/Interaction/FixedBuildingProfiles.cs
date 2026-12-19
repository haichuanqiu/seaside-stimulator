using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Keep the stock thickness of trim while the opening and the member's span resize.
    internal sealed class FixedBuildingProfiles : MonoBehaviour
    {
        readonly List<Member> members=new();
        readonly List<BakedMembers> baked=new();
        BoxCollider floorCut;
        WalkDoor slidingDoor;
        float openingWidth;

        [System.Flags]
        enum Axes { X = 1, Y = 2, Z = 4 }
        enum Pivot { Center, DoorEdge, DoorTrack, FloorRail, FloorStile }

        [System.Serializable]
        struct Trim
        {
            public Transform target;
            public Axes preserve;
            public Pivot pivot;
        }

        [SerializeField] Trim[] trim = System.Array.Empty<Trim>();
        [SerializeField] MeshFilter[] mouldings = System.Array.Empty<MeshFilter>();
        [SerializeField] MeshFilter[] glazing = System.Array.Empty<MeshFilter>();
        [SerializeField] Renderer handleSurface;
        internal Renderer HandleSurface => handleSurface;

        internal static FixedBuildingProfiles Attach(Transform item,BuildingItemDefinition definition)
        {
            if (!definition.prefab.TryGetComponent<FixedBuildingProfiles>(out _)) return null;
            var profiles = item.GetComponentInChildren<FixedBuildingProfiles>(true);
            if (profiles) profiles.Bind(item);
            return profiles;
        }

        void Bind(Transform item)
        {
            var opening = GetComponentInChildren<RuntimeNegativeSpace>(true);
            if (opening && opening.volume)
            {
                var door = GetComponentInChildren<WalkDoor>(true);
                if (door && door.motion == WalkDoor.Motion.Sliding)
                {
                    slidingDoor = door;
                    openingWidth = opening.volume.size.x;
                }
                if (handleSurface) floorCut = opening.volume;
            }
            foreach (var entry in trim)
                members.Add(new Member(item, entry.target, (int)entry.preserve, entry.pivot));
            BindMeshes(mouldings, false);
            BindMeshes(glazing, true);
            Refresh();

            void BindMeshes(MeshFilter[] filters, bool glass)
            {
                foreach (var filter in filters)
                    if (filter && filter.sharedMesh && filter.sharedMesh.isReadable)
                        baked.Add(new BakedMembers(item,filter,glass));
            }
        }

        void LateUpdate()=>Refresh();
        internal void Refresh()
        {
            if(slidingDoor)slidingDoor.FitSlidingPanels(openingWidth);
            foreach(var member in members)member.Refresh();
            foreach(var mesh in baked)mesh.Refresh();
            if(floorCut)
            {
                // Keep the cut 3 cm inside the 5 cm trim on each side of the pane.
                var scale=floorCut.transform.lossyScale;
                var size=new Vector3(1.9f+.06f/Mathf.Max(.001f,Mathf.Abs(scale.x)),
                    1.9f+.06f/Mathf.Max(.001f,Mathf.Abs(scale.y)),floorCut.size.z);
                if(floorCut.size!=size)floorCut.size=size;
            }
        }
        void OnDestroy()
        {
            foreach(var mesh in baked)mesh.Release();
        }

        static Vector3 AxisLengths(Matrix4x4 matrix) => new Vector3(
            matrix.MultiplyVector(Vector3.right).magnitude,
            matrix.MultiplyVector(Vector3.up).magnitude,
            matrix.MultiplyVector(Vector3.forward).magnitude);

        sealed class Member
        {
            readonly Transform part;
            readonly Vector3 authored,position,reference;
            readonly int fixedAxes;
            readonly int outsideAxis;
            readonly Pivot pivot;
            public Member(Transform item,Transform part,int fixedAxes,Pivot pivot)
            {
                this.part=part;this.fixedAxes=fixedAxes;
                this.pivot=pivot;
                authored=part.localScale;
                position=part.localPosition;
                outsideAxis=pivot==Pivot.FloorRail ? 2 : pivot==Pivot.FloorStile ? 0 : -1;
                reference=AxisLengths(item.worldToLocalMatrix*part.parent.localToWorldMatrix*
                    Matrix4x4.Rotate(part.localRotation));
            }
            public void Refresh()
            {
                if(!part)return;
                var scale=AxisLengths(part.parent.localToWorldMatrix*Matrix4x4.Rotate(part.localRotation));
                var target=authored;
                for(int axis=0;axis<3;axis++)
                    if((fixedAxes & (1<<axis))!=0)target[axis]*=reference[axis]/Mathf.Max(.001f,scale[axis]);
                if(pivot==Pivot.DoorEdge)
                {
                    var edge=position;
                    edge.x+=Mathf.Sign(position.x)*(authored.x-target.x)*.5f;
                    part.localPosition=edge;
                }
                else if(pivot==Pivot.DoorTrack)
                    part.localPosition=position+Vector3.up*((target.y-authored.y)*.5f);
                else if(outsideAxis>=0)
                {
                    var offset=position;
                    offset[outsideAxis]+=Mathf.Sign(position[outsideAxis])*(target[outsideAxis]-authored[outsideAxis])*.5f;
                    part.localPosition=offset;
                    if(outsideAxis==2)target.x+=.1f*(reference.x/Mathf.Max(.001f,scale.x)-1f);
                }
                if(part.localScale!=target)part.localScale=target;
            }
        }

        // The timber meshes are authored from separately modelled sticks and mouldings.
        // Find each piece once, including split shading vertices, and retain its cross section.
        sealed class BakedMembers
        {
            readonly MeshFilter filter;
            readonly MeshCollider collider;
            readonly Mesh original;
            readonly Vector3 reference;
            readonly Vector3[] authored,vertices,centers;
            readonly int[] fixedAxes;
            Mesh mesh;
            Vector3 previous=Vector3.one;

            public BakedMembers(Transform item,MeshFilter filter,bool glass)
            {
                this.filter=filter;
                original=filter.sharedMesh;
                if(filter.TryGetComponent<MeshCollider>(out var hit) && hit.sharedMesh==original)collider=hit;
                reference=AxisLengths(item.worldToLocalMatrix*filter.transform.localToWorldMatrix);
                authored=original.vertices;
                vertices=new Vector3[authored.Length];
                centers=new Vector3[authored.Length];
                fixedAxes=new int[authored.Length];
                var links=new int[authored.Length];
                var positions=new Dictionary<Vector3Int,int>();
                int Find(int i)
                {
                    while(i!=links[i]){links[i]=links[links[i]];i=links[i];}
                    return i;
                }
                for(int i=0;i<links.Length;i++)
                {
                    links[i]=i;
                    var position=Vector3Int.RoundToInt(authored[i]*100000f);
                    if(positions.TryGetValue(position,out int same))links[i]=same;
                    else positions.Add(position,i);
                }
                for(int sub=0;sub<original.subMeshCount;sub++)
                {
                    var triangles=original.GetTriangles(sub);
                    for(int i=0;i<triangles.Length;i+=3)
                    {
                        int root=Find(triangles[i]);
                        links[Find(triangles[i+1])]=root;
                        links[Find(triangles[i+2])]=root;
                    }
                }
                var bounds=new Dictionary<int,Bounds>();
                for(int i=0;i<links.Length;i++)
                {
                    int root=Find(i);
                    if(bounds.TryGetValue(root,out var box))box.Encapsulate(authored[i]);
                    else box=new Bounds(authored[i],Vector3.zero);
                    bounds[root]=box;
                }
                for(int i=0;i<links.Length;i++)
                {
                    var box=bounds[Find(i)];
                    centers[i]=box.center;
                    Vector3 size=Vector3.Scale(box.size,reference);
                    if(glass)fixedAxes[i]=4;
                    else
                    {
                        float longest=Mathf.Max(size.x,size.y,size.z);
                        int mask=0;
                        for(int axis=0;axis<3;axis++)
                            if(size[axis]<longest*.65f || longest<.19f)mask|=1<<axis;
                        fixedAxes[i]=mask;
                    }
                }
            }

            public void Refresh()
            {
                if(!filter)return;
                var scale=AxisLengths(filter.transform.localToWorldMatrix);
                var compensation=new Vector3(reference.x/Mathf.Max(.001f,scale.x),
                    reference.y/Mathf.Max(.001f,scale.y),reference.z/Mathf.Max(.001f,scale.z));
                if(compensation==previous)return;
                previous=compensation;
                if(!mesh)
                {
                    mesh=Object.Instantiate(original);
                    mesh.name=original.name+" (fixed trim)";
                    mesh.MarkDynamic();
                }
                for(int i=0;i<vertices.Length;i++)
                {
                    var vertex=authored[i];
                    for(int axis=0;axis<3;axis++)
                        if((fixedAxes[i] & (1<<axis))!=0)
                            vertex[axis]=centers[i][axis]+(vertex[axis]-centers[i][axis])*compensation[axis];
                    vertices[i]=vertex;
                }
                mesh.SetVertices(vertices);
                mesh.RecalculateBounds();
                filter.sharedMesh=mesh;
                if(collider){collider.sharedMesh=null;collider.sharedMesh=mesh;}
            }
            public void Release()
            {
                if(mesh)BuildingGeometry.MeshBuilder.Release(mesh);
            }
        }
    }
}
