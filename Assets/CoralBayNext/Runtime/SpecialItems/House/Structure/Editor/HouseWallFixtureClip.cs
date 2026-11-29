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
        void LateUpdate()
        {
            if(source&&source.Target&&source.Target.IntersectsRoomCut(source))FixtureCut?.Invoke(this);
        }
    }
}
