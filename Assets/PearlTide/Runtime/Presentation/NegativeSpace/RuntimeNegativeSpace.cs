using System.Collections.Generic;
using UnityEngine;
namespace PearlTide.Presentation
{
    // Immutable outline in cutter coordinates. A horizontal slab intersects the
    // swept wall at its own elevation, even when two storeys share a platform.
    internal sealed class FloorCutProfile
    {
        readonly Vector2[] outline;
        readonly Vector2 center;
        readonly float peak;
        readonly (float width,float depth,float height)[] section;

        internal FloorCutProfile(Vector2[] outline,Vector2 center,(float,float,float)[] section)
        {
            this.outline=outline;
            this.center=center;
            this.section=section;
            foreach(var ring in this.section)peak=Mathf.Max(peak,ring.height);
        }

        public IEnumerable<Vector3> At(Matrix4x4 frame,float top)
        {
            // The cutting box is pitched 90 degrees. Its -Z axis points up.
            float up=frame.MultiplyVector(Vector3.back).y;
            if(up<=.0001f) yield break;
            float h=(top-frame.m13)/up;
            if(h<=.001f || h>peak+.0001f) yield break;
            h=Mathf.Min(h,peak);
            var outer=ScaleAt(h,0,1);
            var inner=ScaleAt(h,section.Length-1,-1);
            var size=Vector2.Lerp(outer,inner,.35f);
            foreach(var point in outline)
            {
                var p=center+Vector2.Scale(point-center,size);
                yield return frame.MultiplyPoint3x4(new Vector3(p.x,p.y,-h));
            }
        }

        Vector2 ScaleAt(float height,int i,int step)
        {
            while(section[i].height<height)
            {
                var a=section[i];
                i+=step;
                var b=section[i];
                if(b.height>=height)
                    return Vector2.Lerp(new Vector2(a.width,a.depth),new Vector2(b.width,b.depth),
                        Mathf.InverseLerp(a.height,b.height,height));
            }
            return new Vector2(section[i].width,section[i].depth);
        }
    }

    // The box's local Z is the cutting direction; X/Y define the opening.
    public sealed class RuntimeNegativeSpace : MonoBehaviour
    {
        public BoxCollider volume;
        public bool floorOpening;
        [Tooltip("Continue this floor opening through intersecting decks of the same house.")]
        public bool cutSupportingDeck;
        internal FloorCutProfile Profile { get; private set; }

        internal void SetProfile(FloorCutProfile profile)
        {
            Profile = profile;
            hasHousePose = false; // Editing the curve can leave the bounds unchanged.
            RefreshTarget();
        }
        internal RuntimeCutSurface target;
        public RuntimeCutSurface Target => target;
        internal Matrix4x4 previousMatrix;
        internal Vector3 previousSize, previousCenter;
        internal bool initialized;
        public void RefreshTarget() { initialized=false; }
        internal bool Changed => !initialized || previousMatrix!=volume.transform.localToWorldMatrix || previousSize!=volume.size || previousCenter!=volume.center;
        HouseRoomConnectivity cachedHouse;
        Matrix4x4 housePose;
        bool hasHousePose;
        void OnEnable(){hasHousePose=false;}
        void OnDisable()
        {
            if (!floorOpening || !cachedHouse) return;
            cachedHouse.OpeningsChanged();
            cachedHouse=null;
            hasHousePose=false;
        }
        void OnDestroy(){if(cachedHouse)cachedHouse.OpeningsChanged();}
        void NotifyHouse()
        {
            var house=GetComponentInParent<HouseRoomConnectivity>(true);
            if(cachedHouse!=house && cachedHouse)cachedHouse.OpeningsChanged();
            if(house)
            {
                var pose=house.ToHouse(volume.transform);
                if(house!=cachedHouse || !hasHousePose || pose!=housePose || previousSize!=volume.size || previousCenter!=volume.center)
                    house.OpeningsChanged();
                housePose=pose;hasHousePose=true;
            }
            cachedHouse=house;
        }
        internal void Remember() {NotifyHouse(); previousMatrix=volume.transform.localToWorldMatrix;previousSize=volume.size;previousCenter=volume.center;initialized=true; }
    }
}
