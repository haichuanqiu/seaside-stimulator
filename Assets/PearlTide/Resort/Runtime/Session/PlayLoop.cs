using UnityEngine;
using Cursor=UnityEngine.Cursor;
using UnityEngine.UIElements;
using System.IO;
using System;

namespace PearlResort
{
    internal sealed class ShorePlayLoopController
    {
        readonly IslandPlay _owner;
        internal ShorePlayLoopController(IslandPlay _owner) => this._owner = _owner;

        internal void Receive(IslandPlay.Gain kind,int count=1,Item coral=Item.Empty)
        {
            if(count<=0)return;
            var incoming=kind switch
            {
                IslandPlay.Gain.Shell=>Item.Shell, IslandPlay.Gain.Fish=>Item.Fish,
                IslandPlay.Gain.Seed=>Item.Seed, IslandPlay.Gain.Coconut=>Item.Coconut,
                IslandPlay.Gain.Coral=>coral, _=>Item.Empty
            };
            var previous=_owner.held;
            _owner.Belt.Receive(incoming);
            if(previous!=_owner.held)_owner.ReefUIFeature.RefreshHand();
            _owner.PickupFeedFeature.ShowGain(kind,count,coral);
        }
        internal void DayChanged(bool sleep, int tide)
        {
            foreach(var p in _owner.data.plots)
                if(p.Plant && !p.authored){IslandPlay.Destroy(p.model);p.model=_owner.ShoreWorldFeature.Make(p);}
            _owner.ShoreWorldFeature.Scatter();_owner.MeadowFeature.PlantCover();
            if(sleep)
            {
                _owner.fishing=0;_owner.floatBob.transform.SetParent(_owner.transform);_owner.floatBob.SetActive(false);
                var home=_owner.data.Find(Kind.Home);
                if(home!=null && !home.service){
                    _owner.yaw=home.yaw+90;
                    _owner.jumpHeight=_owner.verticalSpeed=0;
                    _owner.actor.position=_owner.destination=_owner.ShoreWorldFeature.Surface(home.position+Quaternion.Euler(0,home.yaw,0)*Vector3.right*.72f);
                    CameraPose(true);
                }
            }
            _owner.Save();

            _owner.ShoreUIFeature.Toast(tide>0?string.Format(_owner.words.desk.wash,tide):"第 "+_owner.data.day+" 天    ·    "+_owner.Weather);
        }
        internal void CameraPose(bool snap=false)
        {
            var rot=Quaternion.Euler(_owner.tilt,_owner.yaw,0);
            var anchor=_owner.actor.position+Vector3.up*(_owner.view.FirstPerson?1.56f:1.32f);
            if(_owner.activeSeat || _owner.activeSlide)anchor=_owner.SeatInteractionFeature.SeatCameraAnchor();
            var point=_owner.view.Follow(ref anchor,ref rot,_owner.zoom,snap,_owner.beach);
            _owner.view.Visibility(_owner.view.FirstPerson||(point-anchor).sqrMagnitude<.29f,_owner.UsingFacility?null:_owner.heldObject);
            _owner.view.Pose(point,rot,_owner.view.FirstPerson?72:64,snap,true);
        }

        internal void Walk(bool sprint,bool jump, Vector3 motion, float dt)
        {
            if(motion!=Vector3.zero){_owner.route?.Clear();_owner.destination=_owner.actor.position+motion;}
            else if(_owner.route!=null&&_owner.route.Count>0&&IslandPlay.Distance(_owner.actor.position,_owner.destination)<.09f)_owner.destination=_owner.route.Pop();
            var before=_owner.actor.position;
            var dir=_owner.destination-before;
            dir.y=0;
            var step=Vector3.zero;
            if(dir.magnitude>.08f)
            {
                var pos=before+Vector3.ClampMagnitude(dir,Mathf.Min(dt*(sprint?5.5f:3.2f),.24f));
                if(_owner.Outings.Waters.CanMove(before,pos) && _owner.ShoreWorldFeature.Ground(pos)>-99)
                {
                    step=pos-before;
                    step.y=0;
                    _owner.actor.rotation=Quaternion.RotateTowards(_owner.actor.rotation,Quaternion.LookRotation(dir),dt*900);
                }
                else _owner.destination=_owner.actor.position;
            }
            bool supported=PearlTide.Presentation.WalkGroundMovement.MoveStep(_owner.walker,step,
                jump,6.3f,22f,dt,ref _owner.verticalSpeed);
            if(supported)_owner.jumpHeight=0;
            else _owner.jumpHeight=Mathf.Max(.001f,_owner.jumpHeight+_owner.actor.position.y-before.y);
            if(_owner.actor.position.y<=-IslandPlay.SwimEntry && _owner.ShoreWorldFeature.Ground(_owner.actor.position)<=-IslandPlay.SwimEntry)
            {
                var entry=_owner.actor.position;
                _owner.DiveFeature.EnterWater(entry);_owner.SwimmerFeature.SwimView();return;
            }
            if(motion!=Vector3.zero)_owner.destination=_owner.actor.position;
            else if(step.sqrMagnitude>.00001f && IslandPlay.Distance(_owner.actor.position,before)<.0002f)
            {_owner.route?.Clear();_owner.destination=_owner.actor.position;}
            if(_owner.jumpHeight>0)
            {
                    string clip=_owner.verticalSpeed>0?"jumpClip":"fallClip";
                    var state=_owner.playerRig.IsInTransition(0)?_owner.playerRig.GetNextAnimatorStateInfo(0):_owner.playerRig.GetCurrentAnimatorStateInfo(0);
                    _owner.playerRig.speed=1;
                    if(!state.IsName(clip))_owner.playerRig.CrossFadeInFixedTime(clip,.1f);
                    return;
            }
            IslandPlay.Animate(_owner.playerRig,IslandPlay.Distance(_owner.actor.position,before)/Mathf.Max(.001f,dt));
        }

        internal void TickFishing(float dt)
        {
            if(_owner.fishing>0)
            {
                _owner.fishing-=dt;
                if(IslandPlay.Distance(_owner.actor.position,_owner.floatBob.transform.position)>11)
                {_owner.fishing=0;_owner.ShoreUIFeature.Toast("已收竿");}
                else if(_owner.fishing<=0)
                {

                    int kind = _owner.Outings.Waters.Species(_owner.floatBob.transform.position);
                    _owner.data.season.catchByKind[kind]++;
                    _owner.data.Gather(false);
                    _owner.ShoreUIFeature.Toast("钓到了" + FishingWaters.Names[kind]);
                    Receive(IslandPlay.Gain.Fish);
                    _owner.RollEcho();
                    _owner.Save();
                }
                if(_owner.fishing<=0){_owner.floatBob.transform.SetParent(_owner.transform);_owner.floatBob.SetActive(false);}
            }
        }
        internal void Fish()
        {
            if(_owner.fishing>0)return;
            for(int reach=6;reach<=10;reach+=2)
            for(int i=0;i<24;i++)
            {
                var point=_owner.actor.position+Quaternion.Euler(0,_owner.yaw+15*i,0)*Vector3.forward*reach;
                if(_owner.ShoreWorldFeature.Ground(point)>-.13f)continue;
                point.y=.17f;
                _owner.route?.Clear();_owner.destination=_owner.actor.position;
                _owner.actor.LookAt(new Vector3(point.x,_owner.actor.position.y,point.z));
                _owner.floatBob.transform.position=point;
                _owner.floatBob.SetActive(true);
                _owner.fishing=3;
                _owner.ShoreUIFeature.Toast("等鱼上钩…");
                return;
            }
            _owner.ShoreUIFeature.Toast("再靠近海边一点");
        }

        internal void Interact()
        {
            if(_owner.Leading||_owner.modal)return;
            if(_owner.HandPlanting){_owner.PlantHeld();return;}
            if(_owner.held==Item.Rod){Fish();return;}
            if(_owner.nearby!=null)UsePlot(_owner.nearby);
        }

        internal void UsePlot(Plot p)
        {
            _owner.nearby=null;
            if(p.kind==Kind.Shell)
            {
                _owner.ShoreWorldFeature.PlayGather(p,"pickup");
                if(!_owner.data.plots.Remove(p))return;
                IslandPlay.Destroy(p.model);
                if(p.conch>0)
                {
                    _owner.data.conches+=p.conch;
                    _owner.PickupFeedFeature.ShowGain(IslandPlay.Gain.Conch,p.conch,Item.Empty);
                    _owner.Save();return;
                }
                bool souvenir=_owner.data.shellErrand && !_owner.data.opening.Completed;
                _owner.data.Gather(true);
                bool seed=UnityEngine.Random.value<.3f;
                if(seed)_owner.data.seeds++;
                Receive(IslandPlay.Gain.Shell);
                if(seed)Receive(IslandPlay.Gain.Seed);
                if(souvenir)
                {
                    _owner.data.shellErrand=false;
                    _owner.data.familyAlbum=_owner.StartingBeach;
                    _owner.data.echoes++;
                    _owner.PickupFeedFeature.ShowGain(IslandPlay.Gain.Echo,1,Item.Empty);
                    _owner.ShoreUIFeature.Toast("妈收到了照片，问你码头打算建在哪儿。");
                }
                else _owner.RollEcho();

            }
            if(p.Plant && p.model && p.model.TryGetComponent<GardenPlant>(out var plant))
            {
                if(plant.TryHarvest(out var harvest))
                {
                    _owner.ShoreWorldFeature.PlayGather(p,"pickup");
                    _owner.RollEcho();
                    if(harvest==Item.Coconut){_owner.data.coconuts++;Receive(IslandPlay.Gain.Coconut);}
                    else{_owner.data.seeds++;Receive(IslandPlay.Gain.Seed);}
                }
                else if(_owner.held==Item.Can && plant.TryWater(_owner.data.weather==2))
                {
                    _owner.ShoreWorldFeature.PlayGather(p,"water");
                    _owner.RollEcho();
                    IslandPlay.Destroy(p.model);
                    p.model=_owner.ShoreWorldFeature.Make(p);
                    _owner.ShoreUIFeature.Toast("浇好了    ·    今晚加速生长");
                }
            }
            if(p.kind==Kind.Lobby)_owner.ShoreUIFeature.Panel(1);
            _owner.Save();
        }
        internal void Accept(string name)
        {
            int room=_owner.data.FreeRoom();
            if(!_owner.data.CanReceiveGuests||room<0||_owner.data.bookings.Exists(b=>b.name==name))return;
            var pier=_owner.data.Find(Kind.Pier);
            Vector3 seaDir=Vector3.zero;float lowest=0;
            for(int i=0;i<16;i++)
            {
                var dir=Quaternion.Euler(0,22.5f*i,0)*Vector3.forward;
                float h=_owner.ShoreWorldFeature.Ground(pier.position+dir*18);
                if(h<lowest){seaDir=dir;lowest=h;}
            }
            var invitation = SeasonCatalog.Current.Offer(_owner.data, name);
            if (invitation == null && System.Array.Exists(SeasonCatalog.Current.guests, g => g.name == name)) return;
            var booking=new Booking{visit=invitation?.id ?? "ordinary",id=Facilities.Id(),roomId=_owner.data.facilities.RoomAt(room).id,name=name,phase=Stay.Sailing,
                position=pier.position+seaDir*(25+room*5)};
            booking.position.y=.4f;booking.seaStart=booking.position;
            booking.arrival=_owner.data.day+1;booking.departure=booking.arrival+2;
            if(invitation!=null && _owner.data.season.returning.Remove(invitation.id))
                booking.request=true;
            _owner.data.bookings.Add(booking);
            if(invitation!=null && _owner.data.TrackedGuest==null)
                _owner.data.trackedQuest=booking.id;
            _owner.data.nextGuest++;_owner.RollEcho();
            _owner.GetComponent<GuestController>().Spawn(booking);
            _owner.Save();_owner.Close();_owner.ShoreUIFeature.Toast("预约已确认    ·    明天 14:00 乘船抵达");
        }
        internal void GuestChanged(Stay phase)
        {
            if(phase==Stay.InRoom)
            {
                if(_owner.data.familyRead && !_owner.data.firstCheckIn)
                    _owner.ShoreUIFeature.Toast("爸：第一位客人真住下了？行，明天不用回公司报到了。");
                _owner.data.firstCheckIn=true;
            }
            if(phase==Stay.Leaving)Receive(IslandPlay.Gain.Money,900);
            _owner.Save();
        }
    }
}
