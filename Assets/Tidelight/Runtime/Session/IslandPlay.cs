using UnityEngine;

namespace Tidelight
{
    [RequireComponent(typeof(IslandClock), typeof(GuestController), typeof(LagoonRenderer))]
    [RequireComponent(typeof(IslandControls), typeof(BrushAction), typeof(IslandHud))]
    [RequireComponent(typeof(SwimAnimator))]
    public partial class IslandPlay : MonoBehaviour
    {
        internal bool Ready => initialized && isActiveAndEnabled;
        internal bool SimulationPaused => PauseSimulation;
        internal bool InWater => diving;
        internal Vector3 Feet => actor.position;
        internal bool BlockMovement => modal || Scrubbing;
        internal bool IsBuilding => building;
        internal bool PanelOpen => modal;
        internal bool BagVisible => bagOpen;
        internal bool OnDivePlacement => PlacingUnderwater;
        internal Vector3 SwimmerPosition => SwimCenter;
        internal bool Busy => Scrubbing;
        internal bool MenuVisible => pointerMode && !modal && !building && !Scrubbing;
        internal void TogglePointer() { pointerMode=!pointerMode; SyncPointer(); }
        public Design[] designs;
        public GameObject player, visitor, sprout;
        public Camera eye;
        public MeshCollider beach;
        public Light sun;
        public Renderer ocean;
        public Texture2D shoreline;
        public Material solid;
        public TextAsset copy;
        public Mesh[] reefMeshes;
        public Material[] reefMaterials;
        public Sprite[] coralIcons;
        public Texture2D[] icons;
    }
}
