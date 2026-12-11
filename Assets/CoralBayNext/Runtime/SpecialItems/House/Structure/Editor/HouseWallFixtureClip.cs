using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Detects overlap only; the house editor owns deletion and undo.
    [RequireComponent(typeof(RuntimeNegativeSpace))]
    [DefaultExecutionOrder(300)]
    public sealed class HouseWallFixtureClip : MonoBehaviour
    {
        public static event Action<HouseWallFixtureClip> FixtureCut;
        RuntimeNegativeSpace source;
        void Awake(){source=GetComponent<RuntimeNegativeSpace>();}
        BuildingGeometry.CoreOccupancyData observedCore;
        bool structuralChange;
        internal bool StillCut()
        {
            var target=source ? source.Target : null;
            return structuralChange && target && !source.Changed && target.FinishedFixtureCore==observedCore &&
                target.IntersectsRoomCut(source);
        }
        void LateUpdate()
        {
            var target=source ? source.Target : null;
            var core=target ? target.FinishedFixtureCore : null;
            if(core==null || source.Changed)return;
            if(core!=observedCore)
            {
                // A first binding establishes the baseline. Only a subsequent change
                // to the building's solid volumes can evict an existing fixture.
                structuralChange=observedCore!=null;
                observedCore=core;
            }
            if(!structuralChange)return;
            if(StillCut())FixtureCut?.Invoke(this);
            else structuralChange=false;
        }
    }
}
