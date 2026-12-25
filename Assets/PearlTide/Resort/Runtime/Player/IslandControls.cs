using UnityEngine;

namespace PearlResort
{
    [DisallowMultipleComponent]
    public sealed class IslandControls : MonoBehaviour
    {
        IslandPlay player;
        void Start() => player = GetComponent<IslandPlay>();

        void Update()
        {
            if (!player || !player.Ready || player.Busy) return;
            if (!player.PanelOpen && !player.IsBuilding && !player.MenuVisible && !player.Sliding &&
                PearlTide.Presentation.TouchOverlay.Current is { } touch)
            {
                if (player.Seated || player.Leading && player.InWater) touch.ShowStick();
                else
                {
                    touch.Walk(player.InWater,player.Submerged);
                    if (player.OnDivePlacement) touch.Show(PearlTide.Presentation.TouchAction.Rotate);
                }
            }
            if(player.Sliding)
            {
                player.SlideInput(PlayerInputFrame.Read());
                return;
            }
            if(player.Seated)
            {
                player.SeatInput(PlayerInputFrame.Read());
                return;
            }
            var input = PlayerInputFrame.Read(player.WatchEquipped && !player.BagVisible && !player.PanelOpen && !player.IsBuilding && !player.InWater, player.IsBuilding);
            if(player.Leading && !player.PanelOpen)
            {
                player.SyncPointer();
                if(player.InteractionInput(input))return;
                if(input.Perspective)player.ChangeView();
                if(player.InWater)player.DiveTick(input,Time.deltaTime);
                else player.ShoreControls(input,Time.deltaTime);
                return;
            }
            player.ReadWatch(input);
            if (player.BagVisible) { player.BagKeys(input); return; }
            if (input.Cancel)
            {
                if (player.PanelOpen) player.Close();
                else if (player.IsBuilding) { if(!player.CancelTool())player.EndBuild(); }
                else if(!player.CancelGuide())player.TogglePointer();
                return;
            }
            if (player.PanelOpen)
            {
                if(input.Guide)player.AnswerFamily();
                return;
            }
            if (!player.IsBuilding)
            {
                if (input.TogglePointer) player.TogglePointer();
                player.SyncPointer();
                if (player.AutoSlide() || player.InteractionInput(input)) return;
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
