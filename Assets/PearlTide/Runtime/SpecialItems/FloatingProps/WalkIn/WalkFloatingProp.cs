using System;
using UnityEngine;
namespace PearlTide.Presentation
{
    // Anchor the visual waterline to the waves in both camera modes.
    // The parent placement anchor is never moved or written back to the layout.
    [DefaultExecutionOrder(-20)]
    public sealed class WalkFloatingProp : ResidentAttraction, IIslandInteraction, IMovingSurface
    {
        [Tooltip("Fraction of the visual height submerged at rest.")]
        [Range(0f,1f)] public float submergedFraction = .38f;
        [Tooltip("Floating hull used to measure draft. Excludes cargo such as fruit and glasses.")]
        public Renderer hull;
        public enum Seating { None, Ring, DoubleMattress }
        public Seating seating;
        FloatSeat[] seats = Array.Empty<FloatSeat>();
        WalkFacility deckFacility;
        internal bool Floating => floating;
        Vector3 paddle;
        float bottomOffset, visualHeight;
        Transform visual;
        Collider[] colliders;
        bool[] colliderStates;
        Vector3 offset,velocity;
        float radius;
        bool floating, positioned;
        Vector3 seaAnchor;
        bool trackingSea;
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        void Awake()
        {
            visual=new GameObject("Floating visual").transform;
            visual.SetParent(transform,false);
            for(int i=transform.childCount-1;i>=0;i--){var child=transform.GetChild(i);if(child!=visual)child.SetParent(visual,false);}
            colliders=GetComponentsInChildren<Collider>(true);colliderStates=new bool[colliders.Length];
            for(int i=0;i<colliders.Length;i++)colliderStates[i]=colliders[i].enabled;
            var renderers=visual.GetComponentsInChildren<Renderer>();var bounds=new Bounds(transform.position,Vector3.one);
            if(renderers.Length>0){bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);}
            var hullBounds = hull ? hull.bounds : bounds;
            deckFacility = visual.GetComponentInChildren<WalkFacility>();
            bottomOffset = hullBounds.min.y - transform.position.y;
            visualHeight = hullBounds.size.y;
            radius=Mathf.Sqrt(bounds.extents.x*bounds.extents.x+bounds.extents.z*bounds.extents.z);
            if (seating != Seating.None)
            {
                seats = new FloatSeat[seating == Seating.Ring ? 1 : 2];
                for (int i = 0; i < seats.Length; i++)
                {
                    var slot = new GameObject(seating == Seating.Ring ? "Ring seat" : "Float berth");
                    slot.transform.SetParent(visual, false);
                    slot.transform.localPosition = seats.Length == 1 ? Vector3.zero :
                        new Vector3(i == 0 ? -.38f : .38f, 0, 0);
                    seats[i] = slot.AddComponent<FloatSeat>();
                    seats[i].Initialize(this);
                }
            }
        }
        internal void Paddle(Vector3 movement) => paddle += Vector3.ProjectOnPlane(movement, Vector3.up);
        // Physics colliders are disabled while the swimmer can push the visual hull.
        public bool TryGetSeaContact(out Bounds bounds)
        {
            bounds = default;
            if (!isActiveAndEnabled || !trackingSea || !floating || !visual) return false;
            float diameter = Mathf.Max(.2f, radius * 1.4142f);
            bounds = new Bounds(visual.position + Vector3.up * (bottomOffset + visualHeight*.5f),
                new Vector3(diameter, visualHeight, diameter));
            return true;
        }

        internal bool OnWater(out float height)
        {
            var anchor=transform.position;
            if(WalkWater.PoolSurface(anchor-Vector3.up*.05f,out height)&&Mathf.Abs(anchor.y-height)<.22f)return true;
            height=WalkWater.MeanSeaLevel;
            if (!SeaPlacement(anchor,height)) return false;
            var p=anchor+offset;
            height=WalkWater.SeaHeight(p,Time.time,height);
            return !FindBed(p,height,out var bed) || height-visualHeight*submergedFraction>bed.point.y;
        }
        bool SeaPlacement(Vector3 anchor,float mean) =>
            (trackingSea && (anchor-seaAnchor).sqrMagnitude<.0001f) ||
            Mathf.Abs(anchor.y-mean)<=.22f || Mathf.Abs(anchor.y)<=.22f;

        bool FindBed(Vector3 p,float level,out RaycastHit bed)
        {
            float top = Mathf.Max(p.y,level)+.55f;
            int count = Physics.RaycastNonAlloc(new Vector3(p.x,top,p.z),Vector3.down,groundHits,
                top-level+Mathf.Max(.35f,visualHeight),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            bed=default;
            for (int i=0;i<count;i++)
            {
                var hit=groundHits[i];
                if(hit.transform.IsChildOf(transform)||hit.normal.y<.6f||hit.collider is CharacterController)continue;
                if (!bed.collider || hit.distance<bed.distance) bed=hit;
            }
            return bed.collider;
        }
        void LateUpdate()
        {
            var player=IslandWalkPlayer.Active;
            float height=WalkWater.MeanSeaLevel;
            bool inPool=WalkWater.PoolSurface(transform.position-Vector3.up*.05f,out float poolHeight) &&
                Mathf.Abs(transform.position.y-poolHeight)<.22f;
            if(!inPool && !SeaPlacement(transform.position,height)){Restore();return;}
            bool grounded = positioned && !floating && !inPool;
            trackingSea=!inPool;
            seaAnchor=transform.position;
            positioned=true;
            if(inPool) height=poolHeight;
            if(player && (player.Paused||player.MenuOpen)){paddle=Vector3.zero;return;}
            float dt=Mathf.Min(Time.deltaTime,.05f);
            var desired=Vector3.ClampMagnitude(-offset*.45f,.38f);
            bool occupied = deckFacility && deckFacility.InUse;
            foreach (var seat in seats) occupied |= seat.InUse;
            if (occupied) desired = Vector3.ClampMagnitude(paddle,1f);
            else desired=AvoidPlayer(desired,transform.position+offset,radius,height,player);
            if (grounded) desired=Vector3.zero;
            paddle=Vector3.zero;
            desired=Vector3.ClampMagnitude(desired,.8f);velocity=Vector3.MoveTowards(velocity,desired,1.4f*dt);
            offset+=velocity*dt;offset.y=0;
            var position=transform.position+offset;
            if(inPool){WalkWater.ClampToPool(transform.position,ref position,radius);height=poolHeight;offset=position-transform.position;offset.y=0;}
            Quaternion tilt = Quaternion.identity;
            floating=true;
            if(!inPool)
            {
                float probe = Mathf.Clamp(radius * .55f,.15f,1.5f);
                float right = WalkWater.SeaHeight(position+Vector3.right*probe,Time.time,height);
                float front = WalkWater.SeaHeight(position+Vector3.forward*probe,Time.time,height);
                height = WalkWater.SeaHeight(position,Time.time,height);
                var normal = new Vector3(height-right,probe,height-front).normalized;
                if (FindBed(position,height,out var bed) && height-visualHeight*submergedFraction<=bed.point.y)
                {
                    floating=false;
                    velocity=Vector3.zero;
                    height=bed.point.y+visualHeight*submergedFraction;
                    normal=bed.normal;
                }
                tilt = Quaternion.FromToRotation(Vector3.up,normal);
            }
            for(int i=0;i<colliders.Length;i++)
                if(colliders[i]) colliders[i].enabled=(!floating || (!player && ShoreContact.Current==null)) && colliderStates[i];
            position.y = height - bottomOffset - visualHeight * submergedFraction;
            visual.SetPositionAndRotation(position,tilt*transform.rotation);
        }
        internal static Vector3 AvoidPlayer(Vector3 desired, Vector3 position, float radius, float waterHeight, IslandWalkPlayer player)
        {
            if(!player && ShoreContact.Current==null)return desired;
            var center=player?player.transform.position:ShoreContact.Current.Position;
            if(Mathf.Abs(center.y-waterHeight)>=2.3f)return desired;
            var away=position-center;
            away.y=0;
            float distance=away.magnitude, clearance=radius+.42f;
            away=distance>.0001f ? away/distance : Vector3.right;
            float influence=Mathf.Clamp01((clearance+1.2f-distance)/1.2f);
            desired+=away*(1.8f*influence);
            if(distance<clearance+.35f)
            {
                float inward=Vector3.Dot(desired,away);
                if(inward<0)desired-=away*inward;
            }
            return desired;
        }

        void Restore()
        {
            paddle = Vector3.zero;
            trackingSea=false;
            foreach (var seat in seats) if (seat) seat.ResetInteraction(default);
            if(!positioned)return;positioned=floating=false;offset=velocity=Vector3.zero;
            if(visual){visual.localPosition=Vector3.zero;visual.localRotation=Quaternion.identity;}
            for(int i=0;i<colliders.Length;i++)if(colliders[i])colliders[i].enabled=colliderStates[i];
        }
        void OnDisable()=>Restore();
        void IIslandInteraction.ResetInteraction(InteractionReset reason)=>Restore();
    }
}
