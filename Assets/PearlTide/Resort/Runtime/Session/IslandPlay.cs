using UnityEngine;

namespace PearlResort
{
    [RequireComponent(typeof(IslandClock), typeof(GuestController), typeof(LagoonRenderer))]
    [RequireComponent(typeof(IslandControls), typeof(BrushAction), typeof(IslandHud))]
    [RequireComponent(typeof(SwimAnimator))]
    public partial class IslandPlay : MonoBehaviour, PearlTide.Presentation.IShoreLife, PearlTide.Presentation.IShorePlan
    {
        internal Transform land;
        Vector3 landing;
        string savePath;
        bool away;
        readonly PearlTide.Presentation.ShoreContact shoreContact=new();
        BodyTransition bodyTransition;
        SwimAnimator swimAnimator;

        void BlendMotion(float seconds,float lift=0)
        {
            bodyTransition.Begin(seconds,lift);
            view.BlendFromCurrent(seconds);
        }

        void LateUpdate()
        {
            if(!Ready || !actor || !actor.gameObject.activeInHierarchy)
            {
                shoreContact.Release();
                return;
            }
            if(UsingFacility)PoseOnSeat();
            if(!climbing)swimAnimator.Present();
            bodyTransition.Apply();
            if(UsingFacility||climbing){shoreContact.Release();return;}
            // The swimming root rotates around the hips and is not a contact point.
            shoreContact.Present(actor,diving ? SwimCenter : actor.position,
                !diving && jumpHeight<=0, diving, actor.up, true);
        }

        string shoreName;
        System.Action renovate;
        public System.Action<string> Navigate {get;set;}
        System.Action<PearlTide.Presentation.ShoreRole> submit;
        void RequestPreset(Kind kind)
        {
            if(!NativeStructure(kind)){BeginBuild(kind);return;}
            if(building)EndBuild();
            submit(Role(kind));
        }
        readonly System.Collections.Generic.Dictionary<PearlTide.Presentation.ShoreRole,Sprite> serviceIcons=new();
        public void ServiceIcon(PearlTide.Presentation.ShoreRole role,Sprite icon)=>serviceIcons[role]=icon;
        static PearlTide.Presentation.ShoreRole Role(Kind kind)=>kind switch {
                Kind.Pier=>PearlTide.Presentation.ShoreRole.Pier,
                Kind.Lobby=>PearlTide.Presentation.ShoreRole.Reception,
                Kind.Room=>PearlTide.Presentation.ShoreRole.Suite,
                Kind.Home=>PearlTide.Presentation.ShoreRole.Home,
                Kind.Boardwalk=>PearlTide.Presentation.ShoreRole.Walkway,
                _=>throw new System.ArgumentOutOfRangeException(nameof(kind))
            };
        internal static bool NativeStructure(Kind kind)=>kind<=Kind.Room||kind==Kind.Boardwalk;
        PearlTide.Presentation.ShoreService[] services;
        public void ReceiveServices(PearlTide.Presentation.ShoreService[] points)
        {
            services=points;
            if(initialized)data.facilities.RefreshServices(points);
        }
        public bool Started => initialized;
        public bool Occupied => !initialized || Leading || building || modal || Scrubbing || diving || UsingFacility;
        public int Stays => data?.visits ?? 0;
        public bool Opened => data!=null && data.Level>=2 && data.opening.Completed;
        public Vector3 Position => actor ? actor.position : landing;
        public void Arrive(Transform environment, Camera camera,Vector3 entry,string file,string title,System.Action build,System.Action<PearlTide.Presentation.ShoreRole> prepare)
        {
            land=environment; eye=camera; landing=entry;savePath=file;renovate=build;shoreName=title;submit=prepare;
            float size=0;
            foreach(var candidate in land.GetComponentsInChildren<MeshCollider>())
            {
                var s=candidate.bounds.size;
                if(!candidate.isTrigger && s.x*s.z>size)
                {size=s.x*s.z;beach=candidate;}
            }
        }
        public void Suspend(bool state)
        {
            if(away==state)return;
            if(state && UsingFacility)StandUp();
            away=state;
            if(state){shoreContact.Release();bodyTransition?.Clear();}
            if(!initialized)return;
            ui.style.display=state?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;
            actor.gameObject.SetActive(!state);
            if(state)
            {
                Save();
                UnityEngine.Cursor.lockState=CursorLockMode.None;
                UnityEngine.Cursor.visible=true;
            }
            else {CameraPose(true);SyncPointer();}
        }
        public void Leave(){Save();gameObject.SetActive(false);Destroy(gameObject);}
        internal bool Ready => initialized && !away && isActiveAndEnabled;
        internal bool SimulationPaused => PauseSimulation;
        internal bool InWater => diving;
        internal bool Submerged => submerged;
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
        [SerializeField] Texture2D slideIcon;
    }
}
