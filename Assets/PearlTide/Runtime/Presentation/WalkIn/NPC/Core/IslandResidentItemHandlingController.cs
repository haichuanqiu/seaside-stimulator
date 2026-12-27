using System;
using System.Collections;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class IslandResidentItemHandlingController
    {
        readonly IslandResident _owner;
        internal IslandResidentItemHandlingController(IslandResident _owner) => this._owner = _owner;

        internal IEnumerator TransferItem(Transform item, Vector3 surfacePoint, ItemGrip grip, bool placing, Func<bool> stillHeld)
        {
            if (!_owner || !_owner.isActiveAndEnabled || _owner.avatar == null || !item || !stillHeld()) yield break;
            _owner.avatar.BeginPickup(grip.left);
            float t = 0;
            while (t < 1)
            {
                float contact = Mathf.SmoothStep(0, 1, (t - .32f) / .22f);
                item.position = Vector3.Lerp(surfacePoint, _owner.Hands.GripPoint(grip), placing ? 1f - contact : contact);
                yield return null;
                if (!_owner || !_owner.isActiveAndEnabled || !item || !stillHeld()) yield break;
                t += _owner.Delta / WalkAvatar.PickupDuration;
            }
            item.position = placing ? surfacePoint : _owner.Hands.GripPoint(grip);
        }
    }
}
