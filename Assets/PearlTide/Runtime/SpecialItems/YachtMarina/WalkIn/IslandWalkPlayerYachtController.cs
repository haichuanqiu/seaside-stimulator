using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class IslandWalkPlayerYachtController
    {
        readonly IslandWalkPlayer _owner;
        internal IslandWalkPlayerYachtController(IslandWalkPlayer _owner) => this._owner = _owner;

        internal void CarryWithVessel()=>_owner.Deck.Carry(_owner.body,ref _owner.yaw);
    }
}
