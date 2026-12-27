using UnityEngine;
using UnityEngine.UIElements;
using System;

namespace PearlResort
{
    internal sealed class ShoreDiveController
    {
        readonly IslandPlay _owner;
        internal ShoreDiveController(IslandPlay _owner) => this._owner = _owner;

        internal void PaintTarget(Reef site,Plug p,bool focus)
        {
            bool ready=site.Rack?p.days>=2:site.Mature;
            bool patch=_owner.held==Item.Brush&&p.patch;
            if(p.patch)p.patch.Sweep(0,focus&&patch);
            _owner.ReefViewFeature.Highlight(p.surface,focus&&!patch,ready);
        }
        internal void AimReef(Ray ray)
        {
            _owner.target=null;
            Plug choice=null;
            float best=float.PositiveInfinity;
            float limit=_owner.beach.Raycast(ray,out var floor,14)?floor.distance:14;
            bool precision=_owner.held==Item.Brush||_owner.held==Item.Tongs;
            foreach(var r in _owner.Garden.sites)
            {
                if(r.stage==ReefStage.Loose)continue;
                if(r.stage is not (ReefStage.Colony or ReefStage.Giant)&&(r.pos-_owner.diver).sqrMagnitude>100)continue;
                if(precision)
                {
                    bool brushTool=_owner.held==Item.Brush;
                    if(brushTool?!r.Dirty(_owner.Garden.dawn):!r.Mature)continue;
                    foreach(var p in r.plugs)
                    {
                        if(!p.surface || (brushTool?!p.Dirty(_owner.Garden.dawn):r.Rack&&p.days<2))continue;
                        if(!brushTool&&!r.Rack&&p.cell!=0)continue;
                        if(brushTool&&!p.patch)continue;
                        var bounds=brushTool?p.patch.Target:p.Bounds;
                        if(p.picking&&!brushTool)
                        {
                            if(bounds.SqrDistance(_owner.diver)<=64 && p.picking.Raycast(ray,out var contact,limit)
                                && contact.distance<best)
                            {
                                best=contact.distance;choice=p;_owner.target=r;
                            }
                            continue;
                        }
                        float depth=Vector3.Dot(bounds.center-ray.origin,ray.direction);
                        if(depth<=0||(bounds.center-_owner.diver).sqrMagnitude>64)continue;
                        float score;
                        if(bounds.IntersectRay(ray,out float hit)&&hit<=limit)score=hit;
                        else
                        {
                            if(depth>limit)continue;
                            float gap=Mathf.Sqrt(bounds.SqrDistance(ray.GetPoint(depth)));
                            if(gap>Mathf.Min(.16f,depth*.018f))continue;
                            score=15+gap+depth*.002f;
                        }
                        if(brushTool&&_owner.Garden.Obscured(ray,depth-bounds.extents.y-.06f))continue;
                        if(score>=best)continue;
                        best=score;choice=p;_owner.target=r;
                    }
                    continue;
                }
                var delta=r.pos+Vector3.up*(r.Rack?.65f:.3f)-ray.origin;
                float along=Vector3.Dot(delta,ray.direction);
                if(along<.1f||along>limit+r.AimRadius)continue;
                float offset=(delta-ray.direction*along).magnitude;
                if(offset>r.AimRadius+.44f||offset+.05f*along>=best)continue;
                _owner.target=r;best=offset+.05f*along;
            }
            _owner.AimPlug(choice);
        }
        internal void SetupReefs()
        {
            _owner.diving=false;_owner.target=null;_owner.aimedPlug=null;
            if(_owner.Garden.dawn==0)_owner.Garden.dawn=_owner.ReefDay;
            if(_owner.Garden.lastSpawn==0)Replenish();
            foreach(var r in _owner.Garden.sites)_owner.DrawReef(r);
            Sunrise();
        }
        Vector3 FloorAt(Vector3 p){p.y=_owner.ShoreWorldFeature.Ground(p);return p;}
        void Replenish()
        {
            _owner.Garden.sites.RemoveAll(r=>{
                if(r.stage!=ReefStage.Loose)return false;
                if(r.view)IslandPlay.Destroy(r.view);return true;
            });
            _owner.Garden.lastSpawn=_owner.Garden.dawn;
            var random=new System.Random(337*_owner.Garden.dawn);
            int n=0;
            for(int i=0;i<1250&&n<54;i++)
            {
                // Keep a few within reach of the landing, scatter the rest along the coast.
                Vector3 pos=i<110&&n<14
                    ?new Vector3(_owner.spawn.x+(float)(random.NextDouble()-.5)*27,0,_owner.spawn.z-12-(float)random.NextDouble()*31)
                    :new Vector3(-235+(float)random.NextDouble()*460,0,-142+(float)random.NextDouble()*277);
                pos=FloorAt(pos);
                if(!_owner.planting.Seabed(pos,.29f)||!_owner.Garden.Clear(pos,1.15f))continue;
                var r=_owner.Garden.Add(ReefStage.Loose,pos,_owner.Garden.dawn);
                r.stock.Add((n%6)*4+random.Next(4));n++;
            }
        }
        internal void Sunrise()
        {
            if(_owner.ReefDay<=_owner.Garden.dawn)return;
            if(!_owner.Scrubbing)_owner.AimPlug(null);
            int born=_owner.Garden.Sunrise(_owner.ReefDay,(point,radius)=>_owner.planting.Seabed(point,radius,ReefStage.Giant),FloorAt);
            foreach(var r in _owner.Garden.sites)
                if(r.stage==ReefStage.Giant&&r.view==null)r.pos=FloorAt(r.pos);
            Replenish();
            foreach(var r in _owner.Garden.sites)_owner.DrawReef(r);
            if(_owner.Scrubbing)_owner.brush.RefreshScrubSurfaces();
            if(born>0)_owner.ShoreUIFeature.Toast(_owner.reefText.born+born);
            _owner.Save();
        }
        internal void EnterWater(Vector3 point)
        {
            _owner.climbing=null;
            _owner.BlendMotion(.34f);
            _owner.route?.Clear();_owner.fishing=0;_owner.floatBob.SetActive(false);
            _owner.jumpHeight=_owner.verticalSpeed=0;
            _owner.walker.enabled=false;
            _owner.diving=true;_owner.submerged=false;_owner.pointerMode=false;
            _owner.diver=point;_owner.diver.y=.54f;_owner.diveYaw=_owner.yaw;_owner.divePitch=_owner.tilt;
            _owner.lastShore=_owner.actor.position;
            _owner.playerRig.speed=1;
            _owner.playerRig.CrossFadeInFixedTime("idleClip",.12f);

            _owner.target=null;
            _owner.ReefUIFeature.WaterControls(true);
            _owner.ShoreUIFeature.Show("marker",false);
            _owner.SyncPointer();
        }
        internal void Submerge()
        {
            _owner.BlendMotion(.32f);
            _owner.submerged=true;
            _owner.diver.y=-.35f;
            _owner.ReefUIFeature.WaterControls(true);
        }
        internal void RestoreSea()
        {
            if(!_owner.submerged)return;
            _owner.AimPlug(null);
            _owner.submerged=false;
        }
        internal void SurfaceSwim()
        {
            _owner.BlendMotion(.32f);
            RestoreSea();_owner.diver.y=.54f;_owner.target=null;
            _owner.ReefUIFeature.WaterControls(true);
        }
        Vector3 ladderExit;
        bool overLip;

        internal bool ClimbFromWater(Vector3 input,float dt)
        {
            if(!_owner.climbing)
            {
                if(_owner.submerged || _owner.PlacingUnderwater || !_owner.Looking)return false;
                var ladder=PearlTide.Presentation.WalkLadder.Approach(_owner.SwimCenter,Quaternion.Euler(0,_owner.diveYaw,0)*input);
                if(!ladder)return false;
                // Probe the edited deck itself. WalkingSurface only searches near sea level.
                var landing=ladder.Landing;
                int count=Physics.RaycastNonAlloc(landing+Vector3.up*.45f,Vector3.down,_owner.steps,1f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float nearest=float.PositiveInfinity;
                for(int i=0;i<count;i++)
                {
                    var hit=_owner.steps[i];
                    if(hit.normal.y<.65f || hit.transform.IsChildOf(ladder.transform) ||
                        hit.transform.IsChildOf(_owner.actor) || hit.distance>=nearest)continue;
                    nearest=hit.distance;
                    ladderExit=hit.point+Vector3.up*(_owner.walker.skinWidth+.015f);
                }
                if(float.IsInfinity(nearest))return false;
                _owner.climbing=ladder;
                overLip=false;
                _owner.BlendMotion(.25f);
                _owner.actor.position=_owner.SwimCenter-Vector3.up*.85f;
                var facing=Vector3.ProjectOnPlane(ladder.Landing-ladder.StartPoint,Vector3.up);
                _owner.actor.rotation=Quaternion.LookRotation(facing.sqrMagnitude>.001f?facing:Quaternion.Euler(0,_owner.diveYaw,0)*Vector3.forward);
            }
            if(!_owner.climbing.isActiveAndEnabled){_owner.climbing=null;return false;}
            var lip=_owner.climbing.Lip;
            lip.y=Mathf.Max(lip.y,ladderExit.y);
            var goal=overLip?ladderExit:lip;
            _owner.actor.position=Vector3.MoveTowards(_owner.actor.position,goal,2.8f*dt);
            _owner.yaw=_owner.diveYaw;_owner.tilt=Mathf.Clamp(_owner.divePitch,11,55);
            if((_owner.actor.position-goal).sqrMagnitude<.001f)
            {
                if(overLip)
                {
                    _owner.climbing=null;
                    ReturnShore(ladderExit);
                    return true;
                }
                overLip=true;
            }
            _owner.PlayLoopFeature.CameraPose();
            return true;
        }

        internal void ReturnShore(Vector3? deck=null)
        {
            _owner.BlendMotion(.38f);
            RestoreSea();_owner.diving=false;
            _owner.actor.position=_owner.destination=deck??_owner.ShoreWorldFeature.WalkingSurface(_owner.diver);
            _owner.walker.enabled=true;
            _owner.yaw=_owner.diveYaw;_owner.tilt=Mathf.Clamp(_owner.divePitch,11,55);
            _owner.actor.rotation=Quaternion.Euler(0,_owner.yaw,0);
            _owner.ReefUIFeature.WaterControls(false);
            _owner.ShoreUIFeature.Show("reticle",false);
            _owner.PlayLoopFeature.CameraPose();_owner.FindNearby();_owner.Refresh();_owner.Save();
        }
        // Swim motion follows the view, independent of the trailing camera.
        internal void Swim(Vector3 input,bool rise,float distance)
        {
            var direction=Quaternion.Euler(_owner.submerged?_owner.divePitch:0,_owner.diveYaw,0)*input;
            if(_owner.submerged&&rise)
            {
                direction+=Vector3.up;
                if(direction.sqrMagnitude<1)
                {
                    float y=direction.y*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.0152f,.06f,direction.y));
                    direction.y=0;
                    direction=direction.normalized*Mathf.Sqrt(1-y*y)+Vector3.up*y;
                }
            }
            var move=Vector3.ClampMagnitude(direction,1)*distance;
            // Use the swimmer centre, not the posed root, for piles and underwater walls.
            if(move.sqrMagnitude>.000001f && Physics.SphereCast(_owner.SwimCenter,.24f,move.normalized,
                out var barrier,move.magnitude+.015f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                && !_owner.beach.Contains(barrier.collider))
            {
                var allowed=move.normalized*Mathf.Max(0,barrier.distance-.015f);
                move=allowed+Vector3.ProjectOnPlane(move-allowed,barrier.normal);
            }
            var next=_owner.diver+move;
            float bed=_owner.ShoreWorldFeature.Ground(next);
            if(!_owner.Outings.Waters.CanMove(_owner.diver,next)||bed<=-99f){next.x=_owner.diver.x;next.z=_owner.diver.z;bed=_owner.ShoreWorldFeature.Ground(next);}
            if(bed>=-IslandPlay.SwimExit){_owner.diver=next;ReturnShore();return;}
            if(_owner.submerged&&direction.y>0&&next.y>=-.18f){_owner.diver=next;SurfaceSwim();return;}
            next.y=_owner.submerged?Mathf.Clamp(next.y,Mathf.Max(-15,bed+.57f),-.18f):.54f;
            _owner.diver=next;
        }
        internal void DiveAction()
        {
            if(!_owner.diving||_owner.climbing||_owner.modal||_owner.Scrubbing)return;
            if(!_owner.submerged){Submerge();return;}
            if(_owner.PlacingUnderwater)
            {
                _owner.PlantHeld();
                return;
            }
            var r=_owner.target;
            if(_owner.held==Item.Brush||_owner.held==Item.Tongs)
            {
                if(r!=null&&_owner.aimedPlug!=null)_owner.brush.Begin(r,_owner.aimedPlug,_owner.held==Item.Tongs);
                return;
            }
            if(r==null)return;
            if(r.Dirty(_owner.Garden.dawn))
            {
                if(r.Rack)_owner.ReefUIFeature.OpenPouch(r);
                else _owner.ShoreUIFeature.Toast(_owner.reefText.brush);
                return;
            }
            if((r.stage==ReefStage.Nursery||r.stage==ReefStage.Base)&&r.age==0&&(r.Rack||r.Count<r.Capacity))
            {
                int value=(int)_owner.held-(int)(r.Rack?Item.Branch:Item.Young);
                if(value>=0&&value<24&&_owner.Garden.Insert(r,value,_owner.Garden.dawn))
                {_owner.DrawReef(r);_owner.RollEcho();_owner.Save();return;}
                _owner.ReefUIFeature.OpenPouch(r);
            }
            else _owner.ShoreUIFeature.Toast(_owner.ReefUIFeature.Progress(r));
        }
    }
}
