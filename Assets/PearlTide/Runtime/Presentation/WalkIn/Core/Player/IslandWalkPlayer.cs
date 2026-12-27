using UnityEngine;
using UnityEngine.InputSystem;
namespace PearlTide.Presentation
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class IslandWalkPlayer : MonoBehaviour
    {
        IslandWalkPlayerSlideController _slideFeature;
        internal IslandWalkPlayerSlideController SlideFeature => _slideFeature ??= new IslandWalkPlayerSlideController(this);
        IslandWalkPlayerYachtController _yachtFeature;
        internal IslandWalkPlayerYachtController YachtFeature => _yachtFeature ??= new IslandWalkPlayerYachtController(this);
        IslandWalkPlayerClimbController _climbFeature;
        internal IslandWalkPlayerClimbController ClimbFeature => _climbFeature ??= new IslandWalkPlayerClimbController(this);
        IslandWalkPlayerFacilitiesController _facilitiesFeature;
        internal IslandWalkPlayerFacilitiesController FacilitiesFeature => _facilitiesFeature ??= new IslandWalkPlayerFacilitiesController(this);
        public Transform cameraAnchor;
        [SerializeField] GameObject characterPrefab;
        [SerializeField] GameObject[] childModels, youthModels;
        [SerializeField] GameObject[] adultModels;
        [SerializeField] AnimationClip idleClip, walkClip, runClip, jumpClip, fallClip;
        [SerializeField] WalkActionClips actions = new WalkActionClips();
        internal WalkBackpack backpack;
        float idleTime;
        const string PerspectiveKey = "PearlTide.Walk.ThirdPerson";
        internal static bool PreferredThirdPerson => PlayerPrefs.GetInt(PerspectiveKey,1)!=0;
        public bool ThirdPerson { get; private set; }
        WalkAvatar avatar;
        float cameraDistance = 3.2f;
        Quaternion facing;

        internal Ray Aim
        {
            get
            {
                var ray = view.ViewportPointToRay(new Vector3(.5f, .5f));
                if (!ThirdPerson) return ray;
                var origin = cameraAnchor.position;
                // Start just past our own capsule when the follow camera looks through it.
                float depth = Mathf.Max(0, Vector3.Dot(origin - ray.origin, ray.direction));
                ray.origin = ray.GetPoint(depth);
                var target = Physics.Raycast(ray, out var hit, 150f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) ? hit.point : ray.GetPoint(150f);
                return new Ray(origin, target - origin);
            }
        }

        public void SetThirdPerson(bool enabled)
        {
            ThirdPerson = enabled;
            PlayerPrefs.SetInt(PerspectiveKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            Follow();
        }
        internal Transform WorldRoot { get; set; }
        internal Camera ViewCamera => view;
        public float walkSpeed=3.2f,runSpeed=5.5f,jumpSpeed=6.3f,gravity=22f;
        public float mouseSensitivity=.12f,fieldOfView=72f,nearClip=.12f;
        public float swimSpeed=2.45f,swimVerticalSpeed=1.65f,waterLevel=0f;

        internal CharacterController body;internal Camera view;Vector3 home;internal float yaw,pitch=10,vertical,ignoreUntil;
        public static IslandWalkPlayer Active {get;private set;}
        public bool IsSwimming {get;private set;}
        internal Animator VisibleRig => ThirdPerson && avatarVisible ? avatar?.Rig : null;
        public bool TryGetWaterContactLimb(bool left, out Vector3 position)
        {
            position = default;
            if (!ThirdPerson || !avatarVisible || avatar == null) return false;
            var bone = IsSwimming
                ? (left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand)
                : (left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            var limb = avatar.Rig.GetBoneTransform(bone);
            if (!limb) return false;
            position = limb.position;
            return true;
        }
        public bool IsDiving => swimmingMovement.IsDiving;
        public bool TryGetWadingLeg(bool left, float surface, out Vector3 waterline, out float soleY)
        {
            waterline = default;
            soleY = 0;
            if (!TryGetWaterContactLimb(left,out var ankle) || IsSwimming) return false;
            var knee = avatar.Rig.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            if (!knee) return false;
            soleY = ankle.y-.07f*avatar.Rig.humanScale;
            var lower = ankle;
            var upper = knee.position;
            if (surface>upper.y)
            {
                var hip = avatar.Rig.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                if (hip) { lower = upper; upper = hip.position; }
            }
            waterline = Vector3.Lerp(lower,upper,Mathf.InverseLerp(lower.y,upper.y,surface));
            return true;
        }
        readonly WalkSwimming swimmingMovement = new();
        float diveHeadingYaw;
        bool avatarVisible = true;
        internal void ExitWater()
        {
            IsSwimming = false;
            swimmingMovement.Exit(body);
        }

        public bool IsInSea => IsSwimming&&!WalkWater.PoolSurface(transform.position,out _);
        public event System.Action MapToggleRequested;
        public event System.Action WalkEnded;
        float cameraBob,cameraBobVelocity,cameraRoll,cameraRollVelocity;
        public bool Paused {get;private set;}
        public bool MenuOpen {get;private set;}
        public bool IsGrounded=>body&&body.isGrounded;
        int suppressPauseFrame=-1;
        bool pauseShortcutBlocked;
        public bool PauseShortcutBlocked => pauseShortcutBlocked;
        public void SetPauseShortcutBlocked(bool blocked)
        {
            pauseShortcutBlocked=blocked;
            if(!blocked)suppressPauseFrame=Time.frameCount;
        }
        public void SetMenuOpen(bool value)
        {
            if (value) FacilitiesFeature.ClearOpeningAim();
            if(MenuOpen&&!value)suppressPauseFrame=Time.frameCount;
            MenuOpen=value;
            RefreshCursor();
        }
        internal Vector3 IslandFacing=>Quaternion.Euler(0,yaw,0)*Vector3.forward;
        bool charmCursor;
        internal void RefreshCursor()
        {
            bool free=IslandPointer.Mobile||MenuOpen||Paused||charmCursor;
            Cursor.lockState=free?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=free;
        }
        public void Initialize(Camera camera,Vector3 spawn,float heading, Transform vessel = null, Quaternion? arrivalLook = null)
        {
            backpack=GetComponentInChildren<WalkBackpack>(true);
            Active=this;body=GetComponent<CharacterController>();swimmingMovement.Initialize(body);body.enabled=false;transform.position=home=spawn;
            yaw=heading;facing=Quaternion.Euler(0,heading,0);ThirdPerson=PreferredThirdPerson;view=camera;view.fieldOfView=fieldOfView;view.nearClipPlane=nearClip;body.enabled=true;
            if (arrivalLook.HasValue) pitch = Mathf.DeltaAngle(0, arrivalLook.Value.eulerAngles.x);
            // Move establishes isGrounded before Follow samples the first animation.
            // The normal movement loop is suspended during the input handoff.
            if (vessel)
            {
                Deck.Board(vessel,transform.position);
                body.Move(Vector3.down * .12f);
            }
            ignoreUntil=Time.unscaledTime+(vessel ? 0 : .25f);SetPaused(false);Follow();
        }
        public void SetPaused(bool value){if(value)FacilitiesFeature.ClearOpeningAim();Paused=value;RefreshCursor();}
        void OnApplicationFocus(bool focused){if(!focused&&view)SetPaused(true);}
        internal bool CanSpeak => !seat && !slide && !IsSwimming && !Paused && !MenuOpen;
        void Update()
        {
            if(!view)return;if(body.enabled)YachtFeature.CarryWithVessel();
            var k=Keyboard.current;
            var m=IslandPointer.current;
            var touch=TouchOverlay.Current;
            if(m==null || (k==null && touch==null))return;
            bool wantCursor=touch==null&&!MenuOpen&&!Paused&&(k.leftAltKey.isPressed || k.rightAltKey.isPressed);
            if(wantCursor!=charmCursor){charmCursor=wantCursor;RefreshCursor();}
            if(charmCursor)return;
            if(!MenuOpen&&k?.tabKey.wasPressedThisFrame==true){MapToggleRequested?.Invoke();return;}
            if(MenuOpen)return;
            if(k?.escapeKey.wasPressedThisFrame==true){if(!pauseShortcutBlocked&&suppressPauseFrame!=Time.frameCount)SetPaused(!Paused);return;}
            if(Paused||Time.unscaledTime<ignoreUntil)return;
            var delta=m.delta.ReadValue();yaw+=delta.x*mouseSensitivity;pitch=Mathf.Clamp(pitch-delta.y*mouseSensitivity,-85,85);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            float dt=Mathf.Min(Time.deltaTime,.05f);
            if (SlideFeature.UpdateSlide(dt)) { FacilitiesFeature.ClearOpeningAim(); return; }
            var input=touch?.Movement ?? new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            bool jump=touch?.Pressed(TouchAction.Jump) ?? k.spaceKey.wasPressedThisFrame;
            bool rise=touch?.Held(TouchAction.Jump) ?? k.spaceKey.isPressed;
            input=transform.rotation*Vector3.ClampMagnitude(input,1);
            if(climbPhase!=0){FacilitiesFeature.ClearOpeningAim();ClimbFeature.TryClimb(false,input,0,false,dt);return;}
            if(FacilitiesFeature.UseFacilities(touch?.Pressed(TouchAction.Interact) ?? k.fKey.wasPressedThisFrame,
                touch?.Held(TouchAction.Interact) ?? k.fKey.isPressed, jump, input, dt)) return;
            float surface=WalkWater.PoolSurface(transform.position,out float poolSurface)?poolSurface:WalkWater.SeaHeight(transform.position,Time.time,WalkWater.MeanSeaLevel);
            float depth = WalkWater.DepthAt(gameObject.scene,transform.position,surface,transform.position.y);
            bool swimming = WalkWater.CanSwim(depth, IsSwimming);
            if(ClimbFeature.TryClimb(rise,input,surface,swimming,dt)) return;
            if (swimming)
            {
                if (!IsDiving) diveHeadingYaw = yaw;
                IsSwimming = true;
                vertical = 0f;
                swimmingMovement.Move(body, k, input, depth, yaw, pitch, swimSpeed, swimVerticalSpeed, dt);
            }
            else
            {
                if (IsSwimming) { ExitWater(); vertical = -2f; }
                WalkGroundMovement.Move(body, input, jump,
                    touch?.Sprint ?? (k.leftShiftKey.isPressed && !WalkBackpack.HoldingSlotKey(k)), walkSpeed, runSpeed,
                    jumpSpeed, gravity, dt, ref vertical);
            }
            if(transform.position.y<home.y-100){body.enabled=false;transform.position=home;body.enabled=true;vertical=0;}
        }
        readonly ShoreContact shoreContact=new();
        void UpdateGrassTrail()
        {
            if(Active!=this)return;
            var foot=transform.position;
            if(body && body.enabled)foot.y=body.bounds.min.y;
            shoreContact.Present(transform,IsSwimming ? transform.position+Vector3.up*.4f : foot,!IsSwimming && !seat && !slide && body && body.enabled,
                IsSwimming, transform.forward, true);
        }
        void LateUpdate()
        {
            UpdateGrassTrail();
            if (!view) return;
            Follow();
            FacilitiesFeature.UpdateFacilityPrompt();
        }

        internal void EndInteractions()
        {
            if (Active != this) return;
            shoreContact.Release();
            if(!ReferenceEquals(seat,null)) FacilitiesFeature.LeaveSeat();
            ClimbFeature.EndClimb();
            SlideFeature.ReleaseSlide();
            aimedSeat=null;
            FacilitiesFeature.ClearOpeningAim();
            Deck.Release();
            ExitWater();
            vertical=0;
            WalkEnded?.Invoke();
            Active=null;
        }
        void OnDisable()=>EndInteractions();
        internal WalkAvatar CreateAvatar(Transform parent, int residentStyle = -1, ResidentAge age = ResidentAge.Adult)
        {
            var prefab = characterPrefab;
            var models = age == ResidentAge.Child ? childModels : age == ResidentAge.Youth ? youthModels : adultModels;
            if (models == null || models.Length == 0) models = adultModels;
            if (residentStyle >= 0 && models != null && models.Length > 0)
            {
                var model = models[residentStyle % models.Length];
                if (model) prefab = model;
            }
            return new WalkAvatar(prefab, parent, idleClip, walkClip, runClip, jumpClip, fallClip, actions, groundResident: residentStyle >= 0);
        }
        Vector3 actionDirection;
        internal void PlayAction(WalkMotion motion, float speed = 1f) { if (ThirdPerson) avatar?.Play(motion, speed); }
        void OnDestroy()=>avatar?.Dispose();
        float diveEyeBlend;
        void Follow()
        {
            float t=Time.time,activity=Mathf.Clamp01(swimmingMovement.Motion),bob=0,roll=0,pitchBob=0,side=0;
            if(IsSwimming){bob=Mathf.Sin(t*1.35f)*.045f+Mathf.Sin(t*.63f+1.2f)*.025f+Mathf.Sin(t*3.8f)*.028f*activity;roll=Mathf.Sin(t*.82f)*.7f+Mathf.Sin(t*3.1f)*1.05f*activity;pitchBob=Mathf.Cos(t*.71f)*.45f+Mathf.Sin(t*3.8f+1.4f)*.65f*activity;side=Mathf.Sin(t*3.1f+2.1f)*.018f*activity;}
            cameraBob=Mathf.SmoothDamp(cameraBob,bob,ref cameraBobVelocity,IsSwimming?.22f:.12f);cameraRoll=Mathf.SmoothDampAngle(cameraRoll,roll,ref cameraRollVelocity,IsSwimming?.3f:.12f);
            var rotation = Quaternion.Euler(pitch + pitchBob, yaw, cameraRoll);
            diveEyeBlend=Mathf.MoveTowards(diveEyeBlend,IsDiving?1f:0f,Time.deltaTime/.38f);
            var diveEye=transform.TransformPoint(Vector3.up*swimmingMovement.DiveEyeHeight);
            var eye = ((seat ? seat.PlayerEyePosition : null) ??
                Vector3.Lerp(cameraAnchor.position,diveEye,Mathf.SmoothStep(0,1,diveEyeBlend)))
                + Vector3.up * cameraBob + rotation * Vector3.right * side;
            if (ThirdPerson)
            {
                if (avatar == null)
                    avatar = CreateAvatar(transform);
                var offset = rotation * new Vector3(.46f, .15f, -3.2f);
                float limit = Physics.SphereCast(eye, .21f, offset.normalized, out var hit, offset.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    ? Mathf.Max(0, hit.distance - .04f) : offset.magnitude;
                cameraDistance = Mathf.Min(limit, cameraDistance + Time.deltaTime * 5f);
                eye += offset.normalized * cameraDistance;

                var velocity = body.enabled && !Paused && !MenuOpen ? body.velocity : Vector3.zero;
                bool diving = IsSwimming && IsDiving && !seat && !slide;
                if (!diving) velocity.y = 0;
                var heading = diving ? swimmingMovement.Travel : avatar.Throwing ? actionDirection : backpack && backpack.FaceAim ?
                    Vector3.ProjectOnPlane(Aim.direction, Vector3.up) : velocity;
                if (diving)
                {
                    if (heading.sqrMagnitude > .001f)
                    {
                        float horizontal = new Vector2(heading.x, heading.z).magnitude;
                        if (horizontal > .08f)
                            diveHeadingYaw = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
                        float tilt = -Mathf.Atan2(heading.y, horizontal) * Mathf.Rad2Deg;
                        facing = Quaternion.RotateTowards(facing, Quaternion.Euler(tilt, diveHeadingYaw, 0),
                            240f * Time.deltaTime);
                    }
                }
                else
                {
                    var direction = heading.sqrMagnitude > .001f ? heading : transform.forward;
                    facing = Quaternion.RotateTowards(facing, Quaternion.LookRotation(direction),
                        900f * Time.deltaTime);
                }
                bool onLand = !IsSwimming && !slide && !seat;
                idleTime = onLand && IsGrounded && velocity.sqrMagnitude < .01f ? idleTime + Time.deltaTime : 0;
                var motion = seat ? seat.Motion : slide ? slide.Motion : IsSwimming ? WalkMotion.Swim :
                    backpack && backpack.FaceAim ? WalkMotion.Idle :
                    idleTime > 7 ? WalkMotion.Watch : WalkMotion.Idle;
                if (seat || slide)
                {
                    var dir = Vector3.ProjectOnPlane(seat ? seat.Direction : slide.DirectionFor(this), Vector3.up);
                    if (dir.sqrMagnitude > .001f) facing = Quaternion.LookRotation(dir);
                }
                var facility = seat ? (WalkFacility)seat : slide;
                avatarVisible = cameraDistance > (avatarVisible ? .43f : .56f);
                avatar.Update(facility ? facility.RotationFor(this) : facing, avatarVisible, onLand ? velocity.magnitude : 0f,
                    onLand && !IsGrounded && !Paused && !MenuOpen, vertical, walkSpeed, runSpeed, motion, facility ? facility.HipFor(this) : null,
                    !FacilityUsesHands && backpack ? backpack.RightGripRadius : 0,
                    !FacilityUsesHands && backpack ? backpack.LeftGripRadius : 0, itemPose: facility ? facility : null,
                    swimHips: diving ? transform.TransformPoint(body.center) : null);
            }
            else avatar?.Hide();
            view.transform.SetPositionAndRotation(eye, rotation);
        }
        internal bool TryBallCenter(WalkBeachBall ball, out Vector3 center)
        {
            center = default;
            if (!ThirdPerson || avatar == null || !backpack || cameraDistance <= .48f || FacilityUsesHands) return false;
            bool left = backpack.LeftBall == ball;
            if (!left && backpack.RightBall != ball) return false;
            center = avatar.GripPoint(ball.Grip(left));
            return true;
        }
        internal void PlayBallThrow(Vector3 direction, bool left = false)
        {
            actionDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (left && ThirdPerson) avatar?.BeginLob(true);
            else PlayAction(WalkMotion.Throw);
        }
        internal WalkSlide slide;
        public event System.Action SlideStarted;
        internal void NotifySlideStarted() => SlideStarted?.Invoke();
        public event System.Action<WalkSlide,float> SlideEnded;
        public event System.Action<float> SlideProgress;
        internal void ReportSlide(float distance) => SlideProgress?.Invoke(distance);
        internal void FinishSlide(WalkSlide slide, float distance) => SlideEnded?.Invoke(slide,distance);

        internal Collider nearbySlideEntrance;

        void OnTriggerEnter(Collider other) => SlideFeature.TrackSlideEntrance(other);
        void OnTriggerStay(Collider other) => SlideFeature.TrackSlideEntrance(other);
        void OnTriggerExit(Collider other)
        {
            if (nearbySlideEntrance == other) nearbySlideEntrance = null;
        }
        internal readonly DeckMotion Deck=new();
        internal int climbPhase;
        internal WalkFacility seat, aimedSeat;
        internal WalkWindowOpening aimedOpening, heldOpening;
        internal bool HasFacilityAction => aimedSeat || aimedOpening;
        internal bool FacilityUsesHands => seat && seat.UsesHands;
        internal WalkAvatar VisibleAvatar => ThirdPerson && cameraDistance > .48f ? avatar : null;
        internal RectTransform VisibleFacilityPrompt => facilityPrompt && facilityPrompt.gameObject.activeInHierarchy ? facilityPrompt : null;

        internal RectTransform facilityPrompt;
        public string FacilityControls => seat ? seat.Controls : null;

        internal void PresentTouchControls(TouchOverlay touch, bool visit)
        {
            if (slide || climbPhase!=0) return;
            if (seat)
            {
                touch.ShowStick();
                touch.Show(TouchAction.Interact,"起身");
                return;
            }
            touch.Walk(IsSwimming,IsDiving);
            if (visit) touch.Show(TouchAction.Return);
            if (HasFacilityAction || heldOpening) touch.Show(TouchAction.Interact,"互动");
            if (!backpack) return;
            if (backpack.TouchBagAvailable) touch.Show(TouchAction.Bag);
            var actions=backpack.ActiveActions;
            if ((actions & HandAction.Shutter)!=0) touch.Show(TouchAction.Use,"拍照");
            else if ((actions & HandAction.Primary)!=0) touch.Show(TouchAction.Use,"使用");
        }
    }
}
