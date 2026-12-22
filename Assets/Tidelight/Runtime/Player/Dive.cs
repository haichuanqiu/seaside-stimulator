using UnityEngine;
using UnityEngine.UIElements;
using System;

namespace Tidelight
{
    public partial class IslandPlay
    {
        ReefGarden Garden=>data.reef;
        bool diving,submerged;
        const float SwimEntry=1.2f,SwimExit=.95f;
        float divePitch,diveYaw;
        Vector3 diver,placementHit;
        Reef target,placementSupport;
        Reef carrying=>placement.Stored(held);
        Reef aimedSite;
        Plug aimedPlug;

        internal void AimPlug(Plug next)
        {
            if(aimedPlug==next)return;
            if(aimedPlug!=null&&aimedPlug.surface)PaintTarget(aimedSite,aimedPlug,false);
            aimedPlug=next;
            aimedSite=next!=null?target:null;
            if(next!=null)PaintTarget(target,next,true);
        }
        void PaintTarget(Reef site,Plug p,bool focus)
        {
            bool ready=site.Rack?p.days>=2:site.Mature;
            bool patch=held==Item.Brush&&p.patch;
            if(p.patch)p.patch.Sweep(0,focus&&patch);
            Highlight(p.surface,focus&&!patch,ready);
        }
        void AimReef(Ray ray)
        {
            target=null;
            Plug choice=null;
            float best=float.PositiveInfinity;
            float limit=beach.Raycast(ray,out var floor,14)?floor.distance:14;
            bool precision=held==Item.Brush||held==Item.Tongs;
            foreach(var r in Garden.sites)
            {
                if(r.stage==ReefStage.Loose)continue;
                if(r.stage is not (ReefStage.Colony or ReefStage.Giant)&&(r.pos-diver).sqrMagnitude>100)continue;
                if(precision)
                {
                    bool brushTool=held==Item.Brush;
                    if(brushTool?!r.Dirty(Garden.dawn):!r.Mature)continue;
                    foreach(var p in r.plugs)
                    {
                        if(!p.surface || (brushTool?!p.Dirty(Garden.dawn):r.Rack&&p.days<2))continue;
                        if(!brushTool&&!r.Rack&&p.cell!=0)continue;
                        if(brushTool&&!p.patch)continue;
                        var bounds=brushTool?p.patch.Target:p.Bounds;
                        if(p.picking&&!brushTool)
                        {
                            if(bounds.SqrDistance(diver)<=64 && p.picking.Raycast(ray,out var contact,limit)
                                && contact.distance<best)
                            {
                                best=contact.distance;choice=p;target=r;
                            }
                            continue;
                        }
                        float depth=Vector3.Dot(bounds.center-ray.origin,ray.direction);
                        if(depth<=0||(bounds.center-diver).sqrMagnitude>64)continue;
                        float score;
                        if(bounds.IntersectRay(ray,out float hit)&&hit<=limit)score=hit;
                        else
                        {
                            if(depth>limit)continue;
                            float gap=Mathf.Sqrt(bounds.SqrDistance(ray.GetPoint(depth)));
                            if(gap>Mathf.Min(.16f,depth*.018f))continue;
                            score=15+gap+depth*.002f;
                        }
                        if(brushTool&&Garden.Obscured(ray,depth-bounds.extents.y-.06f))continue;
                        if(score>=best)continue;
                        best=score;choice=p;target=r;
                    }
                    continue;
                }
                var delta=r.pos+Vector3.up*(r.Rack?.65f:.3f)-ray.origin;
                float along=Vector3.Dot(delta,ray.direction);
                if(along<.1f||along>limit+r.AimRadius)continue;
                float offset=(delta-ray.direction*along).magnitude;
                if(offset>r.AimRadius+.44f||offset+.05f*along>=best)continue;
                target=r;best=offset+.05f*along;
            }
            AimPlug(choice);
        }

        bool legal;
        int ReefDay=>simulation.ReefDay;
        void SetupReefs()
        {
            diving=false;target=null;aimedPlug=null;
            Garden.stored??=new();
            data.reef??=new ReefGarden();
            if(Garden.dawn==0)Garden.dawn=ReefDay;
            if(Garden.lastSpawn==0)Replenish();
            foreach(var r in Garden.sites)DrawReef(r);
            Sunrise();
        }
        Vector3 FloorAt(Vector3 p){p.y=Ground(p);return p;}
        void Replenish()
        {
            Garden.sites.RemoveAll(r=>{
                if(r.stage!=ReefStage.Loose)return false;
                if(r.view)Destroy(r.view);return true;
            });
            Garden.lastSpawn=Garden.dawn;
            var random=new System.Random(337*Garden.dawn);
            int n=0;
            for(int i=0;i<1250&&n<54;i++)
            {
                // Keep a few within reach of the landing, scatter the rest along the coast.
                Vector3 pos=i<110&&n<14
                    ?new Vector3(-158+(float)(random.NextDouble()-.5)*27,0,-41-(float)random.NextDouble()*31)
                    :new Vector3(-235+(float)random.NextDouble()*460,0,-142+(float)random.NextDouble()*277);
                pos=FloorAt(pos);
                if(!placement.Seabed(pos,.29f)||!Garden.Clear(pos,1.15f))continue;
                var r=Garden.Add(ReefStage.Loose,pos,Garden.dawn);
                r.stock.Add((n%6)*4+random.Next(4));n++;
            }
        }
        void Sunrise()
        {
            if(ReefDay<=Garden.dawn)return;
            if(!Scrubbing)AimPlug(null);
            int born=Garden.Sunrise(ReefDay,(point,radius)=>placement.Seabed(point,radius,ReefStage.Giant),FloorAt);
            foreach(var r in Garden.sites)
                if(r.stage==ReefStage.Giant&&r.view==null)r.pos=FloorAt(r.pos);
            Replenish();
            foreach(var r in Garden.sites)DrawReef(r);
            if(Scrubbing)brush.RefreshScrubSurfaces();
            if(born>0)Toast(reefText.born+born);
            Save();
        }
        internal void Dive()
        {
            if(building||modal)return;
            if(!diving){Toast(reefText.shore);return;}
            if(submerged)SurfaceSwim();
            else Submerge();
        }
        void EnterWater(Vector3 point)
        {
            route?.Clear();fishing=0;floatBob.SetActive(false);
            jumpHeight=verticalSpeed=0;
            diving=true;submerged=false;pointerMode=false;
            diver=point;diver.y=.54f;diveYaw=yaw;divePitch=tilt;
            lastShore=actor.position;
            playerRig.CrossFadeInFixedTime("idleClip",.12f);

            target=null;
            WaterControls(true);
            Show("marker",false);
            SyncPointer();
        }
        void Submerge()
        {
            submerged=true;
            diver.y=-.35f;
            WaterControls(true);
        }
        void RestoreSea()
        {
            if(!submerged)return;
            AimPlug(null);
            submerged=false;
            ClearMarinePreview();
        }
        void SurfaceSwim()
        {
            RestoreSea();diver.y=.54f;target=null;
            WaterControls(true);
        }
        void ReturnShore()
        {
            RestoreSea();diving=false;
            actor.position=destination=WalkingSurface(diver);
            yaw=diveYaw;tilt=Mathf.Clamp(divePitch,11,55);
            actor.rotation=Quaternion.Euler(0,yaw,0);
            WaterControls(false);
            Show("reticle",false);
            CameraPose(true);FindNearby();Refresh();Save();
        }
        // Swim motion follows the view, independent of the trailing camera.
        void Swim(Vector3 input,bool rise,float distance)
        {
            var direction=Quaternion.Euler(submerged?divePitch:0,diveYaw,0)*input;
            if(submerged&&rise)
            {
                direction+=Vector3.up;
                if(direction.sqrMagnitude<1)
                {
                    float y=direction.y*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.0152f,.06f,direction.y));
                    direction.y=0;
                    direction=direction.normalized*Mathf.Sqrt(1-y*y)+Vector3.up*y;
                }
            }
            var next=diver+Vector3.ClampMagnitude(direction,1)*distance;
            float bed=Ground(next);
            if(bed<=-99f||Blocked(next)){next.x=diver.x;next.z=diver.z;bed=Ground(next);}
            if(bed>=-SwimExit){diver=next;ReturnShore();return;}
            if(submerged&&direction.y>0&&next.y>=-.18f){diver=next;SurfaceSwim();return;}
            next.y=submerged?Mathf.Clamp(next.y,Mathf.Max(-15,bed+.57f),-.18f):.54f;
            diver=next;
        }
        internal void DiveTick(in PlayerInputFrame input,float dt)
        {
            if(Looking)
            {
                diveYaw+=input.Look.x*ResortView.Sensitivity;
                divePitch=Mathf.Clamp(divePitch-input.Look.y*ResortView.Sensitivity,-83,83);
            }
            view.SwimMotion(input.Movement.magnitude,dt);
            Swim(input.Movement,input.Ascend,Mathf.Min(.24f,dt*(input.Sprint?4.7f:2.45f)));
            if(!diving)return;
            bool placing=PlacingUnderwater;
            bool use=Looking&&input.Primary;
            SwimView();
            if(!submerged)
            {
                if(use)DiveAction();
                return;
            }
            var ray=eye.ViewportPointToRay(new Vector3(.5f,.5f));
            AimReef(ray);
            float reach=6+(carrying?.AimRadius??0);
            bool hit=placing&&placement.Trace(ray,reach+5,beach,out placementHit,out placementSupport)&&Vector3.Distance(placementHit,diver)<=reach;
            if(placing&&placement.SnapEnabled&&input.Rotate)handTurn=(handTurn+90)%360;
            if(placing&&!placement.SnapEnabled&&input.RotateHeld)handTurn=Mathf.Repeat(handTurn+dt*(input.Sprint?18:80),360);
            if(placing&&hit&&Looking)
            {
                ShowMarinePreview(placement.Evaluate(new PlacementChoice(held),placementHit,handTurn,diver,placementSupport),handTurn);
            }
            else HideMarinePreview();
            if(use)DiveAction();
        }
        int ReefCost=>Placement.Price(held);
        internal void StartHeldLift()
        {
            if(submerged&&!modal&&held==Item.Tongs&&target!=null&&!target.Rack)
                brush.Begin(target,aimedPlug,true);
        }
        void DiveAction()
        {
            if(!diving||modal||Scrubbing)return;
            if(!submerged){Submerge();return;}
            if(PlacingUnderwater)
            {
                if(!legal){Toast(reefText.blocked);return;}
                Place(new PlacementChoice(held),placementHit,handTurn,placementSupport);
                return;
            }
            var r=target;
            if(held==Item.Brush||held==Item.Tongs)
            {
                if(r!=null&&aimedPlug!=null)brush.Begin(r,aimedPlug,held==Item.Tongs);
                return;
            }
            if(r==null)return;
            if(r.Dirty(Garden.dawn))
            {
                if(r.Rack)OpenPouch(r);
                else Toast(reefText.brush);
                return;
            }
            if((r.stage==ReefStage.Nursery||r.stage==ReefStage.Base)&&r.age==0&&(r.Rack||r.Count<r.Capacity))
            {
                int value=(int)held-(int)(r.Rack?Item.Branch:Item.Young);
                if(value>=0&&value<24&&Garden.Insert(r,value,Garden.dawn))
                {DrawReef(r);RollEcho();Save();return;}
                OpenPouch(r);
            }
            else Toast(Progress(r));
        }
    }
}
