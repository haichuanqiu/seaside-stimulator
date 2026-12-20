using UnityEngine;
using UnityEngine.InputSystem;
namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class IslandWalkPlayer : MonoBehaviour
    {
        public Transform cameraAnchor;
        [SerializeField] GameObject characterPrefab;
        [SerializeField] GameObject[] childModels, youthModels;
        [SerializeField] GameObject[] adultModels;
        [SerializeField] AnimationClip idleClip, walkClip, runClip, jumpClip, fallClip;
        [SerializeField] WalkActionClips actions = new WalkActionClips();
        WalkBackpack backpack;
        float idleTime;
        const string PerspectiveKey = "CoralBayNext.Walk.ThirdPerson";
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

        CharacterController body;Camera view;Vector3 home;float yaw,pitch=10,vertical,ignoreUntil;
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
        void ExitWater()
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
            if (value) ClearOpeningAim();
            if(MenuOpen&&!value)suppressPauseFrame=Time.frameCount;
            MenuOpen=value;
            RefreshCursor();
        }
        void RefreshCursor()
        {
            bool free=MenuOpen||Paused;
            Cursor.lockState=free?CursorLockMode.None:CursorLockMode.Locked;
            Cursor.visible=free;
        }
        public void Initialize(Camera camera,Vector3 spawn,float heading, Transform vessel = null, Quaternion? arrivalLook = null)
        {
            backpack=GetComponentInChildren<WalkBackpack>(true);
            Active=this;body=GetComponent<CharacterController>();swimmingMovement.Initialize(body);body.enabled=false;transform.position=home=spawn;
            yaw=heading;facing=Quaternion.Euler(0,heading,0);ThirdPerson=PlayerPrefs.GetInt(PerspectiveKey,0)!=0;view=camera;view.fieldOfView=fieldOfView;view.nearClipPlane=nearClip;body.enabled=true;
            // Move establishes isGrounded before Follow samples the first animation.
            // The normal movement loop is suspended during the input handoff.
            if (vessel)
            {
                movingVessel = vessel;
                vesselPosition = vessel.position;
                vesselRotation = vessel.rotation;
                if (arrivalLook.HasValue) pitch = Mathf.DeltaAngle(0, arrivalLook.Value.eulerAngles.x);
                body.Move(Vector3.down * .12f);
            }
            ignoreUntil=Time.unscaledTime+(vessel ? 0 : .25f);SetPaused(false);Follow();
        }
        public void SetPaused(bool value){if(value)ClearOpeningAim();Paused=value;RefreshCursor();}
        void OnApplicationFocus(bool focused){if(!focused&&view)SetPaused(true);}
        internal bool CanSpeak => !seat && !slide && !IsSwimming && !Paused && !MenuOpen;
        void Update()
        {
            if(!view)return;if(body.enabled)CarryWithVessel();var k=Keyboard.current;var m=Mouse.current;if(k==null||m==null)return;
            if(k.tabKey.wasPressedThisFrame){MapToggleRequested?.Invoke();return;}
            if(MenuOpen)return;
            if(k.escapeKey.wasPressedThisFrame){if(!pauseShortcutBlocked&&suppressPauseFrame!=Time.frameCount)SetPaused(!Paused);return;}
            if(Paused||Time.unscaledTime<ignoreUntil)return;
            var delta=m.delta.ReadValue();yaw+=delta.x*mouseSensitivity;pitch=Mathf.Clamp(pitch-delta.y*mouseSensitivity,-85,85);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            float dt=Mathf.Min(Time.deltaTime,.05f);
            if (UpdateSlide(dt)) { ClearOpeningAim(); return; }
            var input=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            input=transform.rotation*Vector3.ClampMagnitude(input,1);
            if(climbPhase!=0){ClearOpeningAim();TryClimb(false,input,0,false,dt);return;}
            if(UseFacilities(k.fKey.wasPressedThisFrame, k.fKey.isPressed, k.spaceKey.wasPressedThisFrame, input, dt)) return;
            float surface=WalkWater.PoolSurface(transform.position,out float poolSurface)?poolSurface:WalkWater.SeaHeight(transform.position,Time.time,waterLevel);
            float depth = WalkWater.DepthAt(gameObject.scene,transform.position,surface,transform.position.y);
            bool swimming = WalkWater.CanSwim(depth, IsSwimming);
            if(TryClimb(k.spaceKey.isPressed,input,surface,swimming,dt)) return;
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
                WalkGroundMovement.Move(body, input, k.spaceKey.wasPressedThisFrame,
                    k.leftShiftKey.isPressed && !WalkBackpack.HoldingSlotKey(k), walkSpeed, runSpeed,
                    jumpSpeed, gravity, dt, ref vertical);
            }
            if(transform.position.y<home.y-100){body.enabled=false;transform.position=home;body.enabled=true;vertical=0;}
        }
        static readonly int GrassTrailId=Shader.PropertyToID("_IslandGrassTrail");
        static readonly int GrassReachId=Shader.PropertyToID("_IslandGrassReach");
        readonly Vector4[] grassTrail=new Vector4[6];
        bool grassInitialized;

        void UpdateGrassTrail()
        {
            if(Active!=this)return;
            var foot=transform.position;
            if(body && body.enabled)foot.y=body.bounds.min.y;
            float contact=IsSwimming || seat || slide || !body || !body.enabled ? 0f : 1f;
            var sample=new Vector4(foot.x,foot.y,foot.z,contact);
            if(!grassInitialized || (foot-(Vector3)grassTrail[0]).sqrMagnitude>9f)
            {
                for(int i=0;i<grassTrail.Length;i++)grassTrail[i]=new Vector4(foot.x,foot.y,foot.z,0);
                grassInitialized=true;
            }
            // A chain of delayed positions keeps the wake continuous even at low frame rates.
            float dt=Time.deltaTime;
            int steps=Mathf.Clamp(Mathf.CeilToInt(dt*90f),1,12);
            float follow=1f-Mathf.Exp(-dt*12f/steps);
            float attack=1f-Mathf.Exp(-dt*34f/steps);
            for(int k=0;k<steps;k++)
            {
                grassTrail[0]=Vector4.Lerp(grassTrail[0],sample,attack);
                for(int i=1;i<grassTrail.Length;i++)
                    grassTrail[i]=Vector4.Lerp(grassTrail[i],grassTrail[i-1],follow);
            }
            float reach=0;
            foreach(var p in grassTrail)reach=Mathf.Max(reach,(foot-(Vector3)p).sqrMagnitude);
            float radius=Mathf.Sqrt(reach)+1f;
            Shader.SetGlobalVectorArray(GrassTrailId,grassTrail);
            Shader.SetGlobalFloat(GrassReachId,radius*radius);
        }
        void LateUpdate()
        {
            UpdateGrassTrail();
            if (!view) return;
            Follow();
            UpdateFacilityPrompt();
        }

        internal void EndInteractions()
        {
            if (Active != this) return;
            grassInitialized=false;
            Shader.SetGlobalFloat(GrassReachId,0f);
            if(!ReferenceEquals(seat,null)) LeaveSeat();
            EndClimb();
            ReleaseSlide();
            aimedSeat=null;
            ClearOpeningAim();
            movingVessel=null;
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
    }
}
