using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    // The backpack owns the tool. Only the current excursion owns a hull.
    internal sealed class KayakRide
    {
        readonly IslandPlay game;
        readonly VisualElement controls;
        readonly Button exit;
        Transform hull,paddle;
        float stroke,speed;
        public bool Active=>hull;
        public Vector3 Entry {get;private set;}

        public KayakRide(IslandPlay game)
        {
            this.game=game;
            controls=game.ui.Q("playLayer");
            exit=game.ui.Q<Button>("kayakExit");
            exit.text=IslandPlay.TouchMode?"下艇":"下艇  F";
            exit.clicked+=Land;
        }

        internal void ShowAction()
        {
            game.ShoreUIFeature.Show("act",true);
            game.ui.Q("act").SetEnabled(true);
            game.ShoreUIFeature.Label("act",IslandPlay.TouchMode?"放下皮划艇":"左键  放下皮划艇");
        }

        bool Open(Vector3 point,Vector3 forward)
        {
            var a=point+forward*1.04f;
            var b=point-forward*1.04f;
            bool Water(Vector3 p)
            {
                float y=game.ShoreWorldFeature.Ground(p);
                return game.Outings.Waters.Contains(p) && y<-.32f && y> -99;
            }
            return Water(point) && Water(a) && Water(b) &&
                !Physics.CheckCapsule(a+Vector3.up*.22f,b+Vector3.up*.22f,.41f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                !Physics.CheckCapsule(point+Vector3.up*.35f,point+Vector3.up*1.13f,.32f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }

        internal void Launch()
        {
            if(!game.Ready || !game.CanLaunch || game.Scrubbing)return;
            var pos=game.Position;
            var yaw=game.diving?game.diveYaw:game.yaw;
            Vector3 forward=Quaternion.Euler(0,yaw,0)*Vector3.forward;
            pos.y=0;
            var start=pos;
            bool clear=false;
            for(float d=game.diving?0:2;d<=4.5f;d+=.25f)
            {
                start=pos+d*forward;
                if(!Open(start,forward))continue;
                if(Physics.Linecast(game.Position+Vector3.up*.85f,start+Vector3.up*.55f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))break;
                clear=true;
                break;
            }
            if(!clear){game.ShoreUIFeature.Toast("请靠近岸边，面向开阔水面");return;}
            var prefab=Resources.Load<GameObject>("PearlResort/Kayak");
            if(!prefab)return;
            Entry=game.diving?game.lastShore:game.actor.position;
            game.BlendMotion(.3f);
            game.walker.enabled=false;
            game.pointerMode=game.diving=false;
            game.route?.Clear();
            game.data.facilities.paths.Cancel();
            game.fishing=game.verticalSpeed=game.jumpHeight=0;
            game.floatBob.SetActive(false);
            game.yaw=yaw;
            game.tilt=Mathf.Clamp(game.tilt,12,50);
            game.SyncPointer();
            game.playerRig.speed=1;
            game.playerRig.CrossFadeInFixedTime("idleClip",.15f);
            game.view.Visibility(false,null);
            hull=Object.Instantiate(prefab,start,Quaternion.LookRotation(forward),game.transform).transform;
            paddle=hull.Find("Paddle");
            speed=stroke=0;
            controls.style.display=DisplayStyle.None;
            exit.style.display=DisplayStyle.Flex;
            Tick(default,0);
        }

        internal void Tick(in PlayerInputFrame input,float dt)
        {
            if(input.Interact||input.Jump||input.Cancel){Land();return;}
            dt=Mathf.Min(.065f,dt);
            game.yaw+=input.Look.x*ResortView.Sensitivity;
            game.tilt=Mathf.Clamp(game.tilt-input.Look.y*ResortView.Sensitivity,7,72);
            var direction=Quaternion.Euler(0,game.yaw,0)*input.Movement;
            if(direction.sqrMagnitude>.001f)
            {
                var heading=Quaternion.RotateTowards(hull.rotation,Quaternion.LookRotation(direction),138*dt);
                if(Open(hull.position,heading*Vector3.forward))hull.rotation=heading;
            }
            float target=Mathf.Max(0,Vector3.Dot(direction,hull.forward))*(input.Sprint?8:5.6f);
            speed=Mathf.MoveTowards(speed,target,dt*6);
            var next=hull.position+hull.forward*(speed*dt);
            if(speed>0 && game.Outings.Waters.CanMove(hull.position,next) && Open(next,hull.forward))hull.position=next;
            else speed=0;
            stroke+=speed*dt*1.12f;
            var at=hull.position;
            at.y=.035f+.025f*Mathf.Sin(2.4f*Time.time);
            hull.position=at;
            game.actor.SetPositionAndRotation(at,hull.rotation);
            float drive=Mathf.Min(1,speed*.48f);
            paddle.localRotation=Quaternion.Euler(0,22*Mathf.Cos(stroke)*drive,32*Mathf.Sin(stroke)*drive);
            var rotation=Quaternion.Euler(game.tilt,game.yaw,0);
            var focus=at+Vector3.up*.77f;
            var back=rotation*Vector3.back;
            float distance=Physics.SphereCast(focus,.18f,back,out var hit,4.6f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore)?Mathf.Max(.5f,hit.distance-.12f):4.6f;
            game.view.Pose(focus+back*distance,rotation,64,false,true);
        }

        internal void Pose()=>game.SeatInteractionFeature.PoseRider(hull.rotation,hull.TransformPoint(0,.29f,-.16f),true,paddle);

        void Land()
        {
            if(!Active)return;
            var at=hull.position;
            var forward=hull.forward;
            Recall();
            game.BlendMotion(.3f);
            // Prefer the nearby bank, otherwise resume surface swimming at the hull.
            for(int i=0;i<8;i++)
            {
                var dir=Quaternion.Euler(0,45*i,0)*forward;
                var p=game.ShoreWorldFeature.WalkingSurface(at+dir*1.85f);
                if(p.y<-.34f||p.y>1.15f||Physics.Linecast(at+Vector3.up*.83f,p+Vector3.up*.65f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)||
                    Physics.CheckCapsule(p+Vector3.up*.32f,p+Vector3.up*1.5f,.27f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                game.actor.position=game.destination=p;
                game.walker.enabled=true;
                game.PlayLoopFeature.CameraPose();game.FindNearby();game.Refresh();game.Save();
                return;
            }
            game.DiveFeature.EnterWater(at);
            game.lastShore=Entry;
            game.SwimmerFeature.SwimView();
        }

        internal void Recall()
        {
            if(!Active)return;
            Object.Destroy(hull.gameObject);
            hull=paddle=null;
            controls.style.display=DisplayStyle.Flex;
            exit.style.display=DisplayStyle.None;
            game.actor.position=game.destination=Entry;
            game.walker.enabled=true;
        }
    }
}
