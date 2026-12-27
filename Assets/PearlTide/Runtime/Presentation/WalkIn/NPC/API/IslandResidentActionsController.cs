using UnityEngine;
using System.Collections;
using UnityEngine.AI;

namespace PearlTide.Presentation
{
    internal sealed class IslandResidentActionsController
    {
        readonly IslandResident _owner;
        internal IslandResidentActionsController(IslandResident _owner) => this._owner = _owner;

        internal void ClearPartner(float cooldown)
        {
            _owner.RestFromSocializing(cooldown);
            _owner.StopRoute();
            _owner.SetRunning(false);
            _owner.partner = null;
            _owner.partnerActivity = null;
            _owner.watching = false;
            _owner.waveRemaining = 0;
        }
    }
}
