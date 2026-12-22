using UnityEngine;

namespace Tidelight
{
    [DisallowMultipleComponent]
    public sealed class IslandControls : MonoBehaviour
    {
        IslandPlay player;
        void Start() => player = GetComponent<IslandPlay>();

        void Update()
        {
            if (!player || !player.Ready || player.Busy) return;
            var input = PlayerInputFrame.Read();
            if (player.BagVisible) { player.BagKeys(input); return; }
            if (input.Cancel)
            {
                if (player.PanelOpen) player.Close();
                else if (player.IsBuilding) { if(!player.CancelTool())player.EndBuild(); }
                else if(!player.CancelGuide())player.TogglePointer();
                return;
            }
            if (player.PanelOpen) return;
            if (!player.IsBuilding)
            {
                if (input.TogglePointer) player.TogglePointer();
                player.SyncPointer();
                if (player.InteractionInput(input)) return;
                if (input.Dive || player.InWater && input.ControlPressed) { player.Dive(); return; }
                if (input.Inventory) { player.OpenBag(); return; }
                if(input.Perspective)player.ChangeView();
                player.ToolInput(input);
                if (player.InWater) { player.DiveTick(input, Time.deltaTime); return; }
            }
            if (!player.IsBuilding && input.Guide) { player.FollowGuide(); return; }
            player.ShoreControls(input, Time.deltaTime);
        }
    }
}
