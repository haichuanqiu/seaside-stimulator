using UnityEngine;
namespace CoralBayNext.Presentation
{
    // The box's local Z is the cutting direction; X/Y define the opening.
    public sealed class RuntimeNegativeSpace : MonoBehaviour
    {
        public BoxCollider volume;
        public bool floorOpening;
        [Tooltip("Continue this floor opening through intersecting decks of the same house.")]
        public bool cutSupportingDeck;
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
