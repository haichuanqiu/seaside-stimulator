using UnityEngine;
using UnityEngine.InputSystem;
namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class IslandWalkPlayer : MonoBehaviour
    {
        public Transform cameraAnchor;
        internal Camera ViewCamera => view;
        public float walkSpeed=3.2f,runSpeed=5.5f,jumpSpeed=6.3f,gravity=22f;
        public float mouseSensitivity=.12f,fieldOfView=72f,nearClip=.12f;
        public float swimSpeed=2.45f,swimVerticalSpeed=1.65f,waterLevel=0f;
        const float SwimEntryDepth = .12f;
        const float SwimExitHeight = .08f;
        const float SwimSurfaceDepth = .16f;

        CharacterController body;Camera view;Vector3 home;float yaw,pitch=10,vertical,ignoreUntil;
        public static IslandWalkPlayer Active {get;private set;}
        WalkSlide slide;float slideT,slideSpeed,slideCooldown;
        public bool IsSwimming {get;private set;}
        public bool IsInSea => IsSwimming&&!WalkWater.PoolSurface(transform.position,out _);
        public event System.Action SlideStarted;
        public event System.Action<WalkSlide,float> SlideEnded;
        public event System.Action<float> SlideProgress;
        public event System.Action MapToggleRequested;
        public event System.Action WalkEnded;
        float rideDistance;
        float swimMotion,cameraBob,cameraBobVelocity,cameraRoll,cameraRollVelocity;
        public bool Paused {get;private set;}
        public bool MenuOpen {get;private set;}
        public bool IsGrounded=>body&&body.isGrounded;
        Transform movingVessel;Vector3 vesselPosition;Quaternion vesselRotation;
        void CarryWithVessel()
        {
            if(movingVessel)
            {
                var turn=movingVessel.rotation*Quaternion.Inverse(vesselRotation);
                body.enabled=false;transform.position=movingVessel.position+turn*(transform.position-vesselPosition);body.enabled=true;
                yaw+=Mathf.DeltaAngle(vesselRotation.eulerAngles.y,movingVessel.eulerAngles.y);
            }
            if(Physics.SphereCast(transform.position+Vector3.up*.3f,.16f,Vector3.down,out var hit,.55f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var yacht=hit.transform.GetComponentInParent<YachtView>();
                movingVessel=yacht&&hit.transform.IsChildOf(yacht.Vessel)?yacht.Vessel:null;
            }
            else movingVessel=null;
            if(movingVessel){vesselPosition=movingVessel.position;vesselRotation=movingVessel.rotation;}
        }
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
        public void Initialize(Camera camera,Vector3 spawn,float heading)
        {
            Active=this;body=GetComponent<CharacterController>();body.enabled=false;transform.position=home=spawn;
            yaw=heading;view=camera;view.fieldOfView=fieldOfView;view.nearClipPlane=nearClip;body.enabled=true;
            ignoreUntil=Time.unscaledTime+.25f;SetPaused(false);Follow();
        }
        public void SetPaused(bool value){Paused=value;RefreshCursor();}
        void OnApplicationFocus(bool focused){if(!focused&&view)SetPaused(true);}
        public SuspendedSeat SeatHammock { get; private set; }
        Vector3 hammockEntry;
        SuspendedSeat aimedHammock;
        public string HammockHint => SeatHammock ? $"WASD 随朝向摇晃    F / 空格 离开{SeatHammock.SeatName}" : aimedHammock ? $"F 坐上{aimedHammock.SeatName}" : null;

        void LeaveHammock()
        {
            SeatHammock = null;
            transform.position = hammockEntry;
            body.enabled = true;
            vertical = 0;
        }

        bool UseHammock(bool interact, bool jump, Vector3 movement, float dt)
        {
            if (!ReferenceEquals(SeatHammock,null))
            {
                if (!SeatHammock || !SeatHammock.isActiveAndEnabled || interact || jump)
                    LeaveHammock();
                else
                {
                    SeatHammock.Push(movement, dt);
                    transform.position = SeatHammock.Seat;
                }
                return true;
            }
            aimedHammock = Physics.Raycast(view.transform.position,view.transform.forward,out var hit,3.5f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ? hit.collider.GetComponentInParent<SuspendedSeat>() : null;
            if (!aimedHammock || !interact) return false;
            hammockEntry=transform.position;
            SeatHammock=aimedHammock;
            aimedHammock=null;
            body.enabled=false;
            movingVessel=null;
            IsSwimming=false;
            transform.position=SeatHammock.Seat;
            SeatHammock.StartSwing();
            return true;
        }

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
            if(!ReferenceEquals(slide,null))
            {
                if(slide && slide.isActiveAndEnabled){AdvanceSlide(dt);return;}
                slide=null;
                body.enabled=true;
                vertical=0;
            }
            var input=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            input=transform.rotation*Vector3.ClampMagnitude(input,1);
            if(UseHammock(k.fKey.wasPressedThisFrame, k.spaceKey.wasPressedThisFrame, input, dt))return;
            if(Time.time>=slideCooldown)foreach(var candidate in Object.FindObjectsByType<WalkSlide>(FindObjectsSortMode.None))if(candidate.CanRide(transform.position,k.fKey.wasPressedThisFrame)){slide=candidate;slideT=0;slideSpeed=slide.initialSpeed;rideDistance=0;body.enabled=false;transform.position=slide.Point(0);vertical=0;var dir=slide.Tangent(0);yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;pitch=18;SlideStarted?.Invoke();return;}
            float surface=WalkWater.PoolSurface(transform.position,out float poolSurface)?poolSurface:WalkWater.SeaHeight(transform.position,Time.time,waterLevel);
            float depth = surface - transform.position.y;
            bool swimming = IsSwimming
                ? depth > -SwimExitHeight && !(body.isGrounded && depth <= SwimEntryDepth)
                : depth > SwimEntryDepth;
            if (swimming)
            {
                IsSwimming = true;
                vertical = 0f;
                swimMotion = Mathf.MoveTowards(swimMotion, input.magnitude, dt * 2.6f);
                bool ascend = k.spaceKey.isPressed;
                bool dive = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
                float rise = ascend ? swimVerticalSpeed : dive ? -swimVerticalSpeed
                    : Mathf.Clamp((depth - 1.3f) * 2.2f, -1.1f, 1.1f);
                float verticalDelta = Mathf.Min(rise * dt, depth - SwimSurfaceDepth);
                body.Move(input * swimSpeed * dt + Vector3.up * verticalDelta);

            }
            else
            {
                if(IsSwimming){IsSwimming=false;vertical=-2;}swimMotion=Mathf.MoveTowards(swimMotion,0,dt*4);
                if(body.isGrounded){vertical=-2;if(k.spaceKey.wasPressedThisFrame)vertical=jumpSpeed;}
                bool sprint = k.leftShiftKey.isPressed && !WalkBackpack.HoldingSlotKey(k);
                vertical-=gravity*dt;body.Move((input*(sprint?runSpeed:walkSpeed)+Vector3.up*vertical)*dt);
            }
            if(transform.position.y<home.y-100){body.enabled=false;transform.position=home;body.enabled=true;vertical=0;}
        }
        void LateUpdate(){if(view)Follow();}
        void AdvanceSlide(float dt)
        {
            var tangent=slide.Tangent(slideT);slideSpeed=Mathf.Min(slide.maxSpeed,slideSpeed+Mathf.Max(1,9.81f*-tangent.normalized.y)*dt);
            slideT=Mathf.Min(1,slideT+slideSpeed*dt/Mathf.Max(.1f,tangent.magnitude));var previous=transform.position;transform.position=slide.Point(slideT);rideDistance+=Vector3.Distance(previous,transform.position);SlideProgress?.Invoke(rideDistance);
            if(slideT<1)return;
            var finished=slide;
            var direction=slide.Tangent(1);direction.y=0;transform.position+=direction.normalized*.65f;
            slide=null;body.enabled=true;vertical=-2;slideCooldown=Time.time+1.5f;
            SlideEnded?.Invoke(finished,rideDistance);
        }
        internal void EndInteractions()
        {
            if (Active != this) return;
            if(!ReferenceEquals(SeatHammock,null)) LeaveHammock();
            slide=null;
            aimedHammock=null;
            movingVessel=null;
            IsSwimming=false;
            swimMotion=vertical=rideDistance=0;
            WalkEnded?.Invoke();
            Active=null;
        }
        void OnDisable()=>EndInteractions();
        void Follow()
        {
            float t=Time.time,activity=Mathf.Clamp01(swimMotion),bob=0,roll=0,pitchBob=0,side=0;
            if(IsSwimming){bob=Mathf.Sin(t*1.35f)*.045f+Mathf.Sin(t*.63f+1.2f)*.025f+Mathf.Sin(t*3.8f)*.028f*activity;roll=Mathf.Sin(t*.82f)*.7f+Mathf.Sin(t*3.1f)*1.05f*activity;pitchBob=Mathf.Cos(t*.71f)*.45f+Mathf.Sin(t*3.8f+1.4f)*.65f*activity;side=Mathf.Sin(t*3.1f+2.1f)*.018f*activity;}
            cameraBob=Mathf.SmoothDamp(cameraBob,bob,ref cameraBobVelocity,IsSwimming?.22f:.12f);cameraRoll=Mathf.SmoothDampAngle(cameraRoll,roll,ref cameraRollVelocity,IsSwimming?.3f:.12f);
            var rotation=Quaternion.Euler(pitch+pitchBob,yaw,cameraRoll);view.transform.SetPositionAndRotation((SeatHammock ? SeatHammock.Seat+Vector3.up*.88f : cameraAnchor.position)+Vector3.up*cameraBob+rotation*Vector3.right*side,rotation);
        }
    }
}
