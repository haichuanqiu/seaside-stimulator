using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    public sealed partial class SurfSession : MonoBehaviour
    {
        public Camera view;
        public Transform board;
        public Transform model;
        public Animator avatar;
        [HideInInspector] public Quaternion[] neutralPose;
        public MeshRenderer sea;
        public MeshRenderer airborne;
        readonly static int RideClock=Shader.PropertyToID("_RideClock");
        readonly static int RunoutClock=Shader.PropertyToID("_RunoutClock");
        readonly static int SurfDrift=Shader.PropertyToID("_SurfDrift");
        readonly static int BoardPose=Shader.PropertyToID("_BoardPose");
        readonly static int BoardMotion=Shader.PropertyToID("_BoardMotion");
        public Texture2D sections;
        public Material sprayMaterial;
        [Range(0,2)] public int cameraMode;
        public float Clock {get; private set;}
        public enum Activity { Carry, Swim, Paddle, Ride }
        public Activity Mode { get; private set; }
        bool Riding => Mode==Activity.Ride;
        float yaw, pitch, rideTime, drift;
        float freeYaw=187, freePitch=15, stroke, motion, depth, ground, boardBlend, glide;
        float ExitFlow => SmoothStep(0,1,InverseLerp(0,.55f,glide));
        bool inside, submerged;
        float impactAge, recovery, push, pocketView;
        int lastImpact=int.MinValue;
        const float TransitionDuration=.43f;
        bool hide, paused, waitRelease, fast, canCatch, looking;
        Vector3 traveller, travelVelocity, boardOffset;
        Quaternion facing, boardStart;
        MaterialPropertyBlock block;
        public ParticleSystem spray;
        bool BoardActive => board && board.gameObject.activeInHierarchy && sections;
        RiderPose rider;
        SurfWater surface;
        CoralBayNext.Presentation.ISandWalkerTracks tracks;
        readonly SurfCamera cameraRig=new SurfCamera();
        Vector3 previous, velocity;
        string status;

        void Awake()
        {
            Bind();
            if(board)LightBoard();
            sea.GetComponentInParent<CoralBayNext.Presentation.IslandReefGardens>()?.SetIslandSeed("postmark");
            if(spray)CreateSpray();
            InitFont();
            ResetRide();
        }

        void Bind()
        {
            block=new MaterialPropertyBlock();
            if(spray && sprayMaterial)sheets??=new SurfSheets(transform,sprayMaterial);
            ApplyWave();
            var ocean=sea.GetComponent<GoodWater.GoodWaterSurface>();
            surface=new SurfWater(sections,ocean,block);
            if(ocean)tracks=ocean.CreateWalkerTracks(gameObject.scene.GetPhysicsScene(),.27f);
            if(board && avatar && model)rider=new RiderPose(avatar,board,model,neutralPose);
        }

        void LightBoard()
        {
            // Local skylight and turquoise bounce, without lighting the sea floor.
            var sky=new UnityEngine.Rendering.SphericalHarmonicsL2();
            sky.AddAmbientLight(new Color(.26f,.275f,.295f));
            sky.AddDirectionalLight(new Vector3(-.36f,.66f,.67f).normalized,new Color(.75f,.85f,1f),.46f);
            var lightBlock=new MaterialPropertyBlock();
            lightBlock.CopySHCoefficientArraysFrom(new[]{sky});
            foreach(var mesh in board.GetComponentsInChildren<Renderer>())
            {
                mesh.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.CustomProvided;
                mesh.SetPropertyBlock(lightBlock);
            }
        }

        void OnEnable()
        {
            if(Application.isPlaying)SetLook(Application.isFocused && !paused);
            // A script reload keeps the clock but drops the pose solver and
            // property block. Restore both surfaces even while Play is paused.
            if (block != null || !Application.isPlaying || !sea || !airborne)
                return;
            Bind();
            if(!BoardActive)return;
            if(Riding)UpdateRide(0,true);
            else Explore(0,0,0,false,true);
        }

        void SetLook(bool capture)
        {
            if(!capture && !looking)return;
            looking=capture;
            Cursor.lockState=capture?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!capture;
        }

        void OnDisable()=>SetLook(false);
        void OnApplicationFocus(bool focused)=>SetLook(focused && !paused && isActiveAndEnabled);

        void Look(Mouse mouse)
        {
            if(mouse==null || paused || !Application.isFocused)return;
            // Unity may release the cursor on Escape even before Input System
            // reports the key. One click restores capture, never a drag.
            if(!looking || Cursor.lockState!=CursorLockMode.Locked)
            {
                if(mouse.leftButton.wasPressedThisFrame)SetLook(true);
                return;
            }
            Orbit(mouse.delta.ReadValue());
        }

        void Orbit(Vector2 delta)
        {
            if(Riding){yaw+=delta.x*.18f;pitch=Clamp(pitch-delta.y*.14f,-12,62);}
            else {freeYaw+=delta.x*.18f;freePitch=Clamp(freePitch-delta.y*.14f,2,68);}
        }

        // Drive both renderers from the same periodic wave even with no
        // rider or board. Only the short wake belongs to the board.
        void ApplyWave()
        {
            sea.GetPropertyBlock(block);
            block.SetFloat(RideClock,Clock);
            block.SetFloat(RunoutClock,Clock+SurfLine.Period);
            block.SetFloat(SurfDrift,drift);
            block.SetVector(BoardMotion,Vector4.zero);
            block.SetVector(BoardPose,Vector4.zero);
            airborne.SetPropertyBlock(block);
            sea.SetPropertyBlock(block);
        }

        // Editor preview still shows the break. Play starts on the beach.
        public void PlacePreview()
        {
            Clock=rideTime=0;
            Mode=Activity.Ride;
            x=-28; q=7.68f; speed=7.25f;
            block??=new MaterialPropertyBlock();
            ApplyWave();
            if(BoardActive)UpdateRide(0,true);
        }

        // Explicit return to the beach. Never reset the sea or the best distance.
        public void ResetRide()
        {
            if(!BoardActive)return;
            ResetTrim();
            Mode=Activity.Carry;
            traveller=new Vector3(-7,0,21);
            traveller.y=surface.Ground(traveller);
            travelVelocity=Vector3.zero;
            speed=motion=stroke=boardBlend=glide=0;
            inside=submerged=false;
            recovery=push=pocketView=0;
            lastImpact=int.MinValue;
            rider?.Transition(traveller,0);
            freeYaw=187;freePitch=15;
            facing=Quaternion.Euler(0,freeYaw,0);
            paused=waitRelease=false;
            sprayBudget=0;
            sheets?.Clear();
            if(spray){spray.Clear();spray.Play();}
            ApplyWave();
            Explore(0,0,0,false,true);
        }

        public void CameraAngle(int mode)
        {
            cameraMode=Clamp(mode,0,2);
            yaw=pitch=0;
            Follow(0,true);
        }

        void Update()
        {
            var k=Keyboard.current;
            float dt=Min(.065f,Time.deltaTime);
            if(k==null){Look(Mouse.current);if(!paused)Step(dt,0,0,false);return;}
            if(k.rKey.wasPressedThisFrame){ResetRide();SetLook(Application.isFocused);}
            if(k.cKey.wasPressedThisFrame)CameraAngle((cameraMode+1)%3);
            if(k.hKey.wasPressedThisFrame)hide=!hide;
            if(k.pKey.wasPressedThisFrame)
            {
                paused=!paused;
                SetLook(!paused && Application.isFocused);
                if(spray){if(paused)spray.Pause();else spray.Play();}
            }
            if(k.escapeKey.wasPressedThisFrame)SetLook(false);
            Look(Mouse.current);
            if(paused){Follow(dt,false);return;}
            if(k.eKey.wasPressedThisFrame)Interact();
            float turn=((k.dKey.isPressed||k.rightArrowKey.isPressed)?1:0)-((k.aKey.isPressed||k.leftArrowKey.isPressed)?1:0);
            float trim=((k.wKey.isPressed||k.upArrowKey.isPressed)?1:0)-((k.sKey.isPressed||k.downArrowKey.isPressed)?1:0);
            fast=k.shiftKey.isPressed;
            Step(dt,turn,trim,k.spaceKey.isPressed);
        }

        public void Step(float dt,float turn,float trim,bool catchWave)
        {
            drift+=dt;
            Clock=Repeat(Clock+dt,SurfLine.Period);
            ApplyWave();
            if(!BoardActive){sheets?.Clear();return;}
            if(!catchWave)waitRelease=false;
            if(!Riding)Explore(dt,turn,trim,catchWave,false);
            else
            {
                // The ride belongs to the local crest, even across the shader's clock wrap.
                rideTime+=dt;
                Ride(dt,turn,trim);
            }
            sheets?.Step(dt,board.position-board.forward*.88f,Riding && snapLeft>0);
        }

        bool CanMount => Mode==Activity.Swim || (depth>.28f && ground<SurfLine.Sea-.14f);

        public void Interact()
        {
            if(paused || !BoardActive)return;
            if(Riding)
            {
                if(Flying)paddleOnLanding=true;
                else LeaveWave();
                return;
            }
            if(Mode==Activity.Paddle)
            {
                Change(submerged || depth>.95f ? Activity.Swim : Activity.Carry);
                travelVelocity*=.43f;
            }
            else if(CanMount)Change(Activity.Paddle);
        }

        void Change(Activity mode)
        {
            // Rebase before saving the old world pose. Changing from feet on
            // the seabed to a floating board must not add the depth twice.
            if(mode==Activity.Carry)traveller.y=ground;
            else if(Mode==Activity.Carry)traveller.y=ground+depth;
            rider?.Transition(traveller,TransitionDuration);
            boardOffset=board.position-traveller;
            boardStart=board.rotation;
            boardBlend=TransitionDuration;
            Mode=mode;
            waitRelease=mode==Activity.Ride;
        }

        void BreakerContact(float dt)
        {
            float localTime=SurfWater.NearbyTime(traveller,Clock);
            int wave=RoundToInt((drift-localTime)/SurfLine.Period);
            bool contact=false;
            inside=Mode!=Activity.Carry && !submerged && wave!=lastImpact &&
                surface.Pocket(traveller,Clock,inside,Mode==Activity.Swim ? .38f : .62f,out contact);
            if(inside && contact)
            {
                // Separate the shoreward impulse from steering so the swimmer
                // can keep facing and swimming out to sea throughout the hit.
                lastImpact=wave;
                inside=false;
                submerged=true;
                glide=impactAge=0;
                push=Mode==Activity.Swim?3.1f:3.65f;
                // Anchor the splash to the open water displaced in front of
                // the swimmer. The diving body and the roof are both off it.
                var hit=traveller+Vector3.forward*.28f;
                hit.y=surface.Height(hit,Clock,lowerFace:1)+.13f;
                ImpactSplash(hit,Vector3.forward*(SurfLine.Speed+push),1.2f);
            }
            if(submerged)
            {
                impactAge+=dt;
                float dz=traveller.z-SurfLine.Crest(traveller.x,localTime);
                // Let the crest pass overhead before recovering on the back.
                // Also allow a player turning shoreward to surface in front.
                if(dz < -3.5f || dz>6.6f || impactAge>2.2f)
                {
                    submerged=false;
                    recovery=1.2f;
                }
            }
            // Once the wave covers the swimmer, let the eye clear the crest
            // without dragging the camera shoreward with the breaking lip.
            pocketView=MoveTowards(pocketView,inside ? 1 : 0,dt*5);
        }

        void Explore(float dt,float turn,float trim,bool catchWave,bool snap)
        {
            var wish=Quaternion.Euler(0,freeYaw,0)*Vector3.ClampMagnitude(new Vector3(turn,0,trim),1);
            bool mounted=Mode==Activity.Paddle;
            float pace=mounted ? (fast?6.5f:4.6f) : Mode==Activity.Swim ? 2.1f : Lerp(fast?5.3f:3.1f,1.95f,Clamp01(depth));
            glide=Max(0,glide-dt);
            Vector3 current=Vector3.forward*(8*ExitFlow);
            travelVelocity=Vector3.Lerp(travelVelocity,wish*pace+current,1-Exp(-dt*(mounted?2.55f:10)));
            speed=travelVelocity.magnitude;
            if(speed>.08f)
            {
                facing=Quaternion.RotateTowards(facing,Quaternion.LookRotation(travelVelocity),dt*(mounted?220:440));
                var displacement=travelVelocity*dt;
                // Use the island mesh for feet, keeping tree canopies and reef
                // props out of the depth query. Stop against solid trunks.
                if(Mode!=Activity.Carry || !Physics.SphereCast(traveller+Vector3.up*.89f,.22f,travelVelocity.normalized,
                    out _,displacement.magnitude,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    traveller+=displacement;
            }
            traveller.z+=push*dt;
            push*=Exp(-3.25f*dt);
            ground=surface.Ground(traveller);
            BreakerContact(dt);
            float lower=inside ? 1 : ExitFlow;
            float WaterAt(Vector3 p)=>surface.Height(p,Clock,lowerFace:lower);
            float water=WaterAt(traveller);
            depth=water-ground;
            if(Mode==Activity.Carry && depth>1.24f)Change(Activity.Swim);
            else if(!submerged && Mode==Activity.Swim && depth<.89f)Change(Activity.Carry);
            else if(!submerged && mounted && (ground>SurfLine.Sea-.045f || depth<.08f))Change(Activity.Carry);
            bool walking=Mode==Activity.Carry;
            float floatY=water;
            if(submerged)
            {
                float dip=Lerp(mounted ? .46f : .68f,.14f,SmoothStep(0,1,impactAge/1.5f));
                floatY=Max(ground+.25f,Min(water-.16f,SurfLine.Sea-dip));
            }
            float verticalRate=recovery>0 && traveller.y<floatY ? 2.65f : 8.5f;
            recovery=Max(0,recovery-dt);
            traveller.y=walking ? ground : snap ? floatY : MoveTowards(traveller.y,floatY,dt*verticalRate);
            tracks?.Tick(traveller,walking,depth,dt);
            motion=MoveTowards(motion,Clamp01(speed/(walking?2.5f:2)),dt*5);
            stroke+=dt*(walking?speed*4.25f:1.4f+speed*1.15f);
            float face=0;
            canCatch=Mode==Activity.Paddle && !submerged && glide<=0 && surface.Takeoff(traveller,Clock,out face);
            if(canCatch && catchWave && !waitRelease && boardBlend<=0)
            {
                Change(Activity.Ride);
                inside=false;
                recovery=pocketView=push=0;
                ResetTrim();
                rideTime=SurfWater.NearbyTime(traveller,Clock);
                x=traveller.x;q=face;
                speed=Max(4.8f,speed);
                status="TRIM";
                previous=traveller;
                UpdateRide(dt,false);
                return;
            }

            Vector3 centre=traveller;
            Quaternion tilt=facing;
            if(walking)
            {
                centre+=facing*new Vector3(.265f,1.035f+.021f*motion*Sin(stroke*2),.04f);
                tilt=facing*Quaternion.Euler(-6,0,-99);
            }
            else
            {
                if(Mode==Activity.Swim)
                {
                    centre+=facing*Vector3.right*.75f;
                    if(!submerged)centre.y+=Clamp(WaterAt(centre)-centre.y,-.22f,.22f);
                }
                Vector3 run=facing*Vector3.forward*.78f;
                float slope=submerged ? -.42f*Exp(-3*impactAge) : (WaterAt(centre+run)-WaterAt(centre-run))/1.56f;
                tilt=facing*Quaternion.Euler(-Clamp(Atan(slope)*Rad2Deg,-32,32),0,Sin(stroke)*motion*2.6f);
                centre.y+=.018f;
            }
            PlaceBoard(centre,tilt,dt,snap);
            previous=board.position;
            if(walking)rider?.Carry(traveller,facing,stroke,motion);
            else if(Mode==Activity.Swim)rider?.Paddle(traveller,facing,stroke,motion,true);
            else rider?.Paddle(board.position,board.rotation,stroke,motion,false);
            rider?.Blend(traveller,dt);
            Follow(dt,snap);
        }

        void PlaceBoard(Vector3 centre,Quaternion tilt,float dt,bool snap)
        {
            boardBlend=Max(0,boardBlend-dt);
            float t=SmoothStep(0,1,boardBlend/TransitionDuration);
            if(!snap && t==0 && !Flying)tilt=Quaternion.Slerp(board.rotation,tilt,1-Exp(-dt*17));
            board.SetPositionAndRotation(Vector3.Lerp(centre,traveller+boardOffset,t),Quaternion.Slerp(tilt,boardStart,t));
        }

        void LeaveWave()
        {
            traveller=board.position;
            Change(Activity.Paddle);
            waitRelease=true;
            travelVelocity=Vector3.ClampMagnitude(Vector3.ProjectOnPlane(velocity,Vector3.up),8);
            // An early exit is still inside the tube. Carry the board down
            // the open face until it has cleared the overhanging lip.
            float age=SurfLine.Age(x,rideTime);
            float gap=traveller.z-SurfLine.Crest(x,rideTime);
            if(age>-10 && age<7 && gap<7)
            {
                glide=.55f+(7-gap)/(8-SurfLine.Speed);
                travelVelocity.z=Max(travelVelocity.z,7);
            }
            facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(board.forward,Vector3.up).normalized);
            ground=surface.Ground(traveller);
            depth=traveller.y-ground;
            tracks?.Tick(traveller,false,depth,0);
            line=Line.Face;
            rail=lean=flight=snapLeft=snapPower=0;
            canCatch=false;
        }

        void Follow(float dt,bool snap)
        {
            if(!view || !BoardActive)return;
            cameraRig.Follow(view,surface,Clock,traveller,Mode,cameraMode,Riding?yaw:freeYaw,
                Riding?pitch:freePitch,q,speed,lean,Riding ? Arc : 0,Max(ExitFlow,pocketView),dt,snap);
        }

        SurfSheets sheets;
        float sprayBudget;
        int nextFan;
        uint rng=173;
        float Rand(){rng=unchecked(1664525*rng+1013904223);return (rng>>8)*(1f/16777216);}

        void CreateSpray()
        {
            spray.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=spray.main;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=220;
            main.gravityModifier=1.7f;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var shape=spray.shape;shape.enabled=false;
            var emission=spray.emission;emission.enabled=false;
            var render=spray.GetComponent<ParticleSystemRenderer>();
            render.sharedMaterial=sprayMaterial;
            render.renderMode=ParticleSystemRenderMode.Stretch;
            render.velocityScale=.011f;
            render.lengthScale=1.21f;
            render.freeformStretching=true;
            render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var size=spray.sizeOverLifetime;
            size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(
                new Keyframe(0,.35f),new Keyframe(.19f,1),new Keyframe(.56f,.84f),new Keyframe(1,0)));
            var col=spray.colorOverLifetime;
            col.enabled=false;
            spray.Play();
        }

        // Each splash has one continuous sheet and a few drops that break
        // free past its scalloped rim. Both use the same initial momentum.
        void Splash(Vector3 root,Vector3 stream,Vector3 jet,float spread,float life,int drops,float size,bool tailFed=false)
        {
            // The off-the-lip fan opens in the plane of the tail sweep,
            // while water displaced by the rails spreads along the surface.
            float seed=Rand();
            var axis=tailFed ? Vector3.Lerp(Vector3.right,Vector3.up,.16f+.34f*seed) : Vector3.up;
            var wing=Vector3.Cross(axis,jet).normalized;
            sheets?.Cast(root,stream,jet,wing*spread,life,seed,tailFed);
            for(int j=0;j<drops;j++)
            {
                float s=2*Rand()-1;
                var v=jet*(.91f+.32f*Rand()-.17f*s*s)+wing*(s*spread*1.22f);
                spray.Emit(new ParticleSystem.EmitParams{
                    position=root+wing*(s*.07f),velocity=v,startSize=size*(.42f+Rand()*.72f),
                    startLifetime=life*(.75f+.45f*Rand()),startColor=Color.white
                },1);
            }
        }

        void ImpactSplash(Vector3 centre,Vector3 momentum,float force)
        {
            if(!spray)return;
            float offset=Rand()*60;
            for(int j=0;j<6;j++)
            {
                var side=Quaternion.AngleAxis(offset+j*60+Rand()*12,Vector3.up)*Vector3.forward;
                var jet=side*(2.65f+Rand()*1.7f)+Vector3.up*(4.1f+Rand()*2.2f);
                Splash(centre+side*.24f-Vector3.up*.055f,momentum*.7f,jet*force+momentum*.29f,2.84f*force,.49f*force,5,.078f);
            }
        }

        void ThrowFan(Vector3 oldTail,float dt)
        {
            if(!spray || dt<=0 || nextFan>=4)return;
            var tail=board.position-board.forward*.82f;
            var stream=Vector3.ClampMagnitude((tail-oldTail)/dt,14);
            var slip=Vector3.ProjectOnPlane(stream-speed*Vector3.right,Vector3.up);
            var outward=Vector3.ProjectOnPlane(-snapSide*board.right,Vector3.up);
            var heading=(outward+Vector3.ClampMagnitude(.13f*slip,.74f)+Vector3.back*2.1f).normalized;
            // Stagger the fans across the sweep instead of making one
            // screen-facing burst. The outside shoulder throws furthest.
            float release=.105f+nextFan*.128f;
            if(SnapPhase<release)return;
            float fraction=Clamp01((SnapPhase-release)*SnapDuration/dt);
            float force=(.59f+.5f*snapPower)*(.86f+.14f*Clamp01(slip.magnitude/8));
            float sweep=nextFan/3f;
            var dir=Quaternion.AngleAxis(snapSide*(sweep-.5f)*72,Vector3.up)*heading;
            var jet=dir*(8.6f-3*sweep)+Vector3.up*(10.9f-3.1f*sweep);
            Splash(Vector3.Lerp(tail,oldTail,fraction),stream,
                Vector3.right*(speed*.34f)+jet*force,5.6f*force,.76f-.14f*sweep,10,.089f,true);
            nextFan++;
        }

        void EmitSpray(float dt)
        {
            if(!spray || Flying || speed<.7f)return;
            float carve=Abs(rail);
            sprayBudget+=dt*(10+5*carve)*(1-TailSlide);
            if(sprayBudget<1)return;
            sprayBudget-=1;
            var stream=Vector3.ClampMagnitude(velocity,13);
            for(int i=0;i<2;i++)
            {
                float side=i==0 ? -1 : 1;
                float force=1+Max(0,side*rail)*.73f+turnTime*.55f;
                var dir=Vector3.ProjectOnPlane(board.right,Vector3.up).normalized*side;
                var root=board.position-board.forward*(.62f+.26f*Rand())+dir*.2f;
                var jet=dir*(1.36f+Rand()*.76f)*force+Vector3.up*(1.92f+.74f*Rand())*force;
                Splash(root,stream,Vector3.ProjectOnPlane(stream,Vector3.up)*.19f+jet,
                    1.54f*force,.245f+.052f*force,3,.068f*force);
            }
        }

        Font labelFont;
        GUIStyle title,small;
        void InitFont()
        {
            foreach(string name in new[]{"Microsoft YaHei","PingFang SC","Noto Sans CJK SC"})
            {
                if(System.Array.IndexOf(Font.GetOSInstalledFontNames(),name)<0)continue;
                labelFont=Font.CreateDynamicFontFromOSFont(name,18);
                break;
            }
        }
        void OnDestroy(){ sheets?.Dispose();if(labelFont)Destroy(labelFont); }
        string Caption()
        {
            if(paused)return labelFont?"暂停":"Paused";
            if(submerged)return labelFont?"被浪卷入":"Washed over";
            if(Mode==Activity.Carry)return labelFont?(CanMount?"涉水 · E 上板":"抱板步行"):"Carrying board";
            if(Mode==Activity.Swim)return labelFont?"扶板游泳 · E 上板":"Swimming · E to mount";
            if(Mode==Activity.Paddle)return labelFont?(canCatch?"空格 · 起乘":"趴板划水"):(canCatch?"Space to catch":"Paddling");
            if(!labelFont)return status;
            return status switch
            {
                "CARVE"=>"压板", "BOTTOM"=>"浪底转向", "BARREL"=>"浪筒", "AIR"=>"腾空",
                "RISE"=>"上浪", "DROP"=>"下切", "SNAP"=>"浪顶回切", "CUTBACK"=>"出筒", "TAIL SLIDE"=>"浪顶甩尾",
                "GRAB"=>"抓板", "SPIN"=>"空中回旋", "SPIN GRAB"=>"回旋抓板", "360"=>"360° 落水", "LAND"=>"落水滑行",
                "WHITEWATER"=>"碎浪", _=>"顺浪滑行"
            };
        }

        string Guidance()
        {
            if(submerged)return labelFont?"保持方向，等浪过去":"Keep swimming";
            if(Riding)
                return labelFont?$"滑行 {meters:0} m    最佳 {best:0} m":$"Ride {meters:0} m   Best {best:0} m";
            if(canCatch)return labelFont?"按住空格即可起乘":"Space to catch";
            if(meters>0 && Mode==Activity.Paddle)
            {
                Vector3 back=new Vector3(-7,0,21)-traveller;
                back.y=0;
                return labelFont?$"沙滩  {back.magnitude:0} m   {Heading(back)}   ·   刚才 {meters:0} m"
                    :$"Beach {back.magnitude:0} m  {Heading(back)}  ·  Ride {meters:0} m";
            }
            if(Mode==Activity.Carry && !CanMount)return labelFont?"走到浅水处上板":"Wade out to mount";
            if(Mode!=Activity.Paddle)return labelFont?"上板后向外海划":"Paddle out to sea";
            return labelFont?"按住空格，等浪靠近":"Hold Space for a wave";
        }

        string Heading(Vector3 delta)
        {
            Vector3 local=Quaternion.Euler(0,-freeYaw,0)*delta.normalized;
            string across=Abs(local.x)<.38f?"":local.x>0?"D":"A";
            string along=Abs(local.z)<.38f?"":local.z>0?"W":"S";
            return along+across;
        }

        string Direction()
        {
            Vector3 line=new Vector3(-12,0,-24)-traveller;
            line.y=0;
            if(line.magnitude<6)return labelFont?"起浪区":"Lineup";
            return labelFont?$"起浪区  {line.magnitude:0} m   {Heading(line)}":$"Lineup  {line.magnitude:0} m   {Heading(line)}";
        }

        void OnGUI()
        {
            if(hide)return;
            title??=new GUIStyle(GUI.skin.label){font=labelFont?labelFont:GUI.skin.font,fontSize=22,fontStyle=FontStyle.Bold};
            small??=new GUIStyle(GUI.skin.label){font=labelFont?labelFont:GUI.skin.font,fontSize=14};
            title.normal.textColor=Color.white;
            small.normal.textColor=new Color(.84f,1,.97f);
            float scale=Clamp(Min(Screen.width/970f,Screen.height/845f),.52f,2.4f);
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            float height=Screen.height/scale;
            void Box(Rect rect,Color col){GUI.color=col;GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;}
            Color dark=new Color(.012f,.093f,.119f,.82f);
            Color mint=new Color(.26f,.98f,.82f);
            Box(new Rect(24,23,240,91),dark);
            Box(new Rect(24,23,4,91),mint);
            string area=Riding?(labelFont?"自由冲浪":"Free surf"):Direction();
            GUI.Label(new Rect(40,30,219,25),area,small);
            GUI.Label(new Rect(39,52,224,36),Riding?$"{speed*3.6f:0} km/h    {Caption()}":Caption(),title);
            GUI.Label(new Rect(40,84,224,25),Guidance(),small);
            string hints;
            if(Riding && Flying)hints=labelFont
                ? "A / D   空中回旋     S   收腿抓板     落水自动回正     E   落水后趴板"
                : "A / D   Spin     S   Grab     Auto land     E   Paddle on landing";
            else if(Riding)hints=labelFont
                ? "W   上浪，冲过浪脊起跳     S   下切加速     A / D   压板，高位急转甩尾     E   趴板"
                : "W   Climb to launch     S   Dive for speed     A / D   Carve or snap at lip     E   Paddle";
            else if(Mode==Activity.Paddle)hints=labelFont
                ? "WASD   划水     Shift   加速     空格   等浪起乘     E   下板"
                : "WASD   Paddle     Shift   Sprint     Space   Catch     E   Dismount";
            else hints=labelFont?"WASD   移动     Shift   跑步     E   浅水上板":"WASD   Move     Shift   Run     E   Mount in water";
            bool captured=looking && Cursor.lockState==CursorLockMode.Locked;
            if(!paused)
                hints+=labelFont?(captured?"     鼠标   环视     Esc   释放鼠标":"     单击   恢复环视")
                    :(captured?"     Mouse   Look     Esc   Cursor":"     Click   Resume look");
            hints+=labelFont?"     C   视角     R   回沙滩     P   暂停     H   隐藏"
                :"     C   View     R   Beach     P   Pause     H   HUD";
            float w=small.CalcSize(new GUIContent(hints)).x+26;
            Box(new Rect(24,height-59,w,35),dark);
            GUI.Label(new Rect(37,height-54,w,28),hints,small);
            GUI.matrix=matrix;
        }
    }
}
