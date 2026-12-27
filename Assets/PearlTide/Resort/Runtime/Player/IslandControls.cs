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
            if(player.InWater || player.UsingFacility || player.Paddling)player.Deck.Release();
            else if(!player.PanelOpen && player.walker.enabled && player.Deck.Carry(player.walker,ref player.yaw))
            {
                player.destination=player.actor.position;
                player.route?.Clear();
            }
            if(player.Paddling)
            {
                PearlTide.Presentation.TouchOverlay.Current?.ShowStick();
                player.Kayak.Tick(PlayerInputFrame.Read(),Time.deltaTime);
                return;
            }
            if (!player.PanelOpen && !player.MenuVisible && !player.Sliding &&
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
            var input = PlayerInputFrame.Read(player.WatchEquipped && !player.BagVisible && !player.PanelOpen && !player.InWater);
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
                else if(!player.CancelGuide())player.TogglePointer();
                return;
            }
            if (player.PanelOpen) return;
            if (input.Guide) { player.ShoreUIFeature.Panel(3); return; }
                if (input.TogglePointer) player.TogglePointer();
                player.SyncPointer();
                if(player.CanLaunch && player.Looking && input.Primary){player.Kayak.Launch();return;}
                if (player.AutoSlide() || player.InteractionInput(input)) return;
                if (input.Dive || player.InWater && input.ControlPressed) { player.Dive(); return; }
                if (input.Inventory) { player.OpenBag(); return; }
                if(input.Perspective)player.ChangeView();
                player.ToolInput(input);
                if (player.InWater) { player.DiveTick(input, Time.deltaTime); return; }
            player.ShoreControls(input, Time.deltaTime);
        }
    }
}
