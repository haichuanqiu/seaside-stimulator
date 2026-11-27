using System;
using System.Collections;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandResident
    {
        IEnumerator TransferItem(Transform item, Vector3 surfacePoint, ItemGrip grip, bool placing, Func<bool> stillHeld)
        {
            if (!this || !isActiveAndEnabled || avatar == null || !item || !stillHeld()) yield break;
            avatar.BeginPickup(grip.left);
            float t = 0;
            while (t < 1)
            {
                float contact = Mathf.SmoothStep(0, 1, (t - .32f) / .22f);
                item.position = Vector3.Lerp(surfacePoint, Hands.GripPoint(grip), placing ? 1f - contact : contact);
                yield return null;
                if (!this || !isActiveAndEnabled || !item || !stillHeld()) yield break;
                t += Delta / WalkAvatar.PickupDuration;
            }
            item.position = placing ? surfacePoint : Hands.GripPoint(grip);
        }
    }
}
