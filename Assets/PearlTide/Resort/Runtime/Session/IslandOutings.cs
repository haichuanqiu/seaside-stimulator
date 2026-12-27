using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using PearlTide.Presentation;

namespace PearlResort
{
    internal sealed class IslandOutings : IDisposable
    {
        readonly IslandPlay game;
        readonly IslandAlbum album;
        public FishingWaters Waters { get; }
        public bool Active {get;private set;}
        public float? LightHour {get;private set;}
        public Booking Guest {get;private set;}
        public bool Walking {get;private set;}
        public Quaternion Facing {get;private set;}
        public Vector3? Hips {get;private set;}
        public Texture2D Photo(string key)=>album.Load(key);
        public Texture2D Thumbnail(ShorePicture picture)=>album.Thumbnail(picture);
        public void RemovePhoto(string key)=>album.Remove(key);
        VisualElement bar,play;
        Button skip,invite,stop,land;
        Label status;
        Pose player,eye;
        Vector3 guestStart;
        bool controller,advance,confirmed;
        Coroutine routine;
        IslandCruise cruise;
        VisitSpot spot;
        string target;

        public IslandOutings(IslandPlay game,Vector3 landing)
        {
            this.game=game;
            album=new IslandAlbum(game);
            Waters=new FishingWaters(game,landing);
        }

        void Bind()
        {
            if(bar!=null)return;
            bar=game.ui.Q("outingBar");
            play=game.ui.Q("playLayer");
            skip=bar.Q<Button>("outingSkip");
            invite=bar.Q<Button>("outingInvite");
            stop=bar.Q<Button>("outingStop");
            land=bar.Q<Button>("outingLand");
            land.clicked+=Disembark;
            status=bar.Q<Label>("outingStatus");
            skip.clicked+=Skip;
            invite.clicked+=Confirm;
            stop.clicked+=Cancel;
        }
        void Disembark()
        {
            if(!Active || cruise==null || land.style.display.value!=DisplayStyle.Flex)return;
            var at=cruise.Landing;
            var face=game.eye.transform.eulerAngles;
            if(Waters.Coast is Vector3 coast && IslandPlay.Distance(at,coast)<32)
                face.y=Quaternion.LookRotation(coast-at).eulerAngles.y;
            Cancel();
            game.yaw=face.y;
            game.tilt=Mathf.Clamp(Mathf.DeltaAngle(0,face.x),10,55);
            game.DiveFeature.EnterWater(at);
            game.SwimmerFeature.SwimView();
        }

        void Skip()=>advance=true;
        void Confirm()=>confirmed=true;
        VisitOffer framing;
        internal void FrameIdea(VisitOffer offer)
        {
            if(Active || offer==null)return;
            game.Close();
            framing=offer;
            Begin(null,null,"idea");
        }

        IEnumerator Compose()
        {
            Stage(framing.title,false,true);
            invite.text="拍摄";
            stop.text="取消";
            var camera=game.eye;
            var origin=eye.position;
            var angles=eye.rotation.eulerAngles;
            if(angles.x>180)angles.x-=360;
            while(true)
            {
                yield return null;
                var pointer=UnityEngine.InputSystem.Pointer.current;
                if(pointer!=null && pointer.press.isPressed && pointer.position.ReadValue().y>Screen.height*.18f)
                {
                    var delta=pointer.delta.ReadValue()* (90f/Screen.height);
                    angles.y+=delta.x;
                    angles.x=Mathf.Clamp(angles.x-delta.y,-75,85);
                    camera.transform.SetPositionAndRotation(origin,Quaternion.Euler(angles));
                }
                if(!confirmed)continue;
                confirmed=false;
                if(framing.Construction!=null && !VisitSpot.InFrame(framing.target,game.land.parent,camera))
                {
                    status.text="请将建好的"+framing.title+"拍进画面";
                    continue;
                }
                break;
            }
            bar.style.display=DisplayStyle.None;
        }

        public void Snapshot()
        {
            if(Active)return;
            game.Close();
            Begin(null,null,"snapshot");
        }

        public bool SailAlone()
        {
            if(Active || Waters.Away || game.Paddling || game.diving || game.data.Follower!=null || game.data.facilities.Host(Kind.Pier)==null ||
                !ValidRoute())return false;
            game.Close();
            Begin(null,null,"travel");
            return true;
        }

        public bool ReturnToPort()
        {
            if(Active || game.Paddling || game.data.Follower!=null || !Waters.Away)return false;
            game.Close();
            game.Deck.Release();
            var home=game.ShoreWorldFeature.WalkingSurface(Waters.center);
            if(game.diving)game.DiveFeature.ReturnShore(home);
            else
            {
                game.walker.enabled=false;
                game.actor.position=game.destination=home;
                game.walker.enabled=true;
            }
            game.route?.Clear();
            game.verticalSpeed=game.jumpHeight=0;
            game.Save();
            game.ShoreUIFeature.Toast("已返回主岛");
            return true;
        }

        internal bool ValidRoute()
        {
            var route=game.data.season.route;
            return route.Count>0 && route.TrueForAll(s=>FishingWaters.Open(game.data.Level,s.site));
        }

        public void Invite(Booking guest,VisitSpot place)
        {
            if(Active || guest==null || guest!=game.data.Follower || !place)return;
            var kind=SeasonCatalog.Current.Find(guest.visit)?.target;
            if(!place.Matches(kind))return;
            var missing=Preparation(kind);
            if(missing!=null)
            {
                game.GetComponent<GuestController>().StayFor(guest)?.PauseWish();
                game.ShoreUIFeature.Toast(missing);
                game.Save();
                return;
            }
            Begin(guest,place,kind);
        }

        public string Preparation(string kind)
        {
            var state=game.data.season;
            int site=Array.IndexOf(FishingWaters.Shows,kind);
            if(site>=0 && !FishingWaters.Open(game.data.Level,site))
                return "海岛 "+FishingWaters.Unlock(site)+" 级开放"+FishingWaters.Places[site];
            return site>=0 && (!ValidRoute() || !state.route.Exists(s=>s.site==site)) ?
                "酒店海岛 → 航线，点选"+FishingWaters.Places[site] :
                kind=="cover" && state.showcase.Count==0 ? "先在主页推荐一张照片" :
                kind=="photo" && state.photos.Count==0 && !(game.Pictures!=null && System.Linq.Enumerable.Any(game.Pictures())) ? "先在主页拍一张照片" : null;
        }

        void Begin(Booking guest,VisitSpot place,string kind)
        {
            Bind();
            Guest=guest;spot=place;target=kind;
            player=new Pose(game.actor.position,game.actor.rotation);
            eye=new Pose(game.eye.transform.position,game.eye.transform.rotation);
            Facing=player.rotation;
            controller=game.walker.enabled;
            if(guest!=null)guestStart=guest.position;
            Active=true;
            game.Deck.Release();
            game.walker.enabled=false;
            game.ui.Q("deskFrame").style.display=DisplayStyle.None;
            play.style.display=DisplayStyle.None;
            land.style.display=DisplayStyle.None;
            bar.style.display=kind=="snapshot"?DisplayStyle.None:DisplayStyle.Flex;
            stop.text=guest==null?"返航":"再等等";
            UnityEngine.Cursor.lockState=CursorLockMode.None;
            UnityEngine.Cursor.visible=true;
            routine=game.StartCoroutine(Run());
        }

        void Stage(string text,bool canSkip=false,bool ask=false)
        {
            land.style.display=DisplayStyle.None;
            status.text=text;
            advance=confirmed=false;
            skip.text="快进";
            invite.text="邀请";
            skip.style.display=canSkip?DisplayStyle.Flex:DisplayStyle.None;
            invite.style.display=ask?DisplayStyle.Flex:DisplayStyle.None;
        }

        IEnumerator Run()
        {
            bool success=false,captured=false;
            var idea=framing;
            string thanks=null;
            try
            {
                yield return null;
                if(Guest!=null && (!spot || !spot.Matches(target)))yield break;
                if(target=="travel" || Array.IndexOf(FishingWaters.Shows,target)>=0)
                {
                    cruise=new IslandCruise(game,Waters);
                    foreach(var leg in game.data.season.route)
                    {
                        Stage("帆船 · 驶向"+FishingWaters.Places[leg.site],true);
                        foreach(var pose in cruise.Travel(leg.site,()=>advance))
                        {
                            Facing=pose;
                            yield return null;
                        }
                        bool match=Guest!=null && target==FishingWaters.Shows[leg.site];
                        if(match)
                        {
                            Stage(Guest.name+" · "+FishingWaters.Places[leg.site],false,true);
                            invite.text=leg.site==0?"一起看日落":"一起观赏";
                            while(!confirmed){if(!spot || !spot.isActiveAndEnabled)yield break;yield return null;}
                        }
                        Stage(FishingWaters.Places[leg.site],!match);
                        if(leg.site==0 && Guest==null)land.text="下船登岛";
                        else land.text="下船";
                        cruise.Arrive(leg.site,match || Guest==null);
                        Facing=cruise.Heading;
                        bool solo=Guest==null;
                        if(solo)
                        {
                            land.style.display=DisplayStyle.Flex;
                            skip.text="继续";
                            if(leg.site==0 && leg==game.data.season.route[game.data.season.route.Count-1])
                                skip.style.display=DisplayStyle.None;
                        }
                        float duration=Mathf.Clamp(leg.seconds,5,20);
                        for(float t=0;(t<duration || solo && leg.site==0) && !advance;t+=Time.unscaledDeltaTime)
                        {
                            if(leg.site==0 && target=="sunset")
                                LightHour=Mathf.Lerp(17.45f,18.18f,Mathf.Clamp01(t/duration));
                            cruise.Present(t/duration);
                            if(Guest!=null && (!spot || !spot.isActiveAndEnabled))yield break;
                            if(match && !captured && t>=duration*.46f)
                            {
                                bar.style.display=DisplayStyle.None;
                                yield return new WaitForEndOfFrame();
                                captured=album.Capture();
                                bar.style.display=DisplayStyle.Flex;
                                match=false;
                                success=true;
                            }
                            yield return null;
                        }
                        land.style.display=DisplayStyle.None;
                        cruise.Depart();
                        if(success)break;
                    }
                }
                else if(Guest!=null)
                {
                    Stage(Guest.name+" · "+SeasonCatalog.Current.Find(Guest.visit).title);
                    Vector3 at=spot.Nearest(player.position);
                    var seat=spot.ClosestSeat(player.position);
                    var slide=target=="slide"?spot.Slide:null;
                    if(!seat && !slide)at=Vector3.MoveTowards(at,player.position,.65f);
                    if(!seat && !slide)at.y=player.position.y;
                    Walking=true;
                    for(float t=0;t<1;t+=Time.unscaledDeltaTime)
                    {
                        if(!spot)yield break;
                        Guest.position=Vector3.Lerp(guestStart,at,Mathf.SmoothStep(0,1,t));
                        if((at-guestStart).sqrMagnitude>.01f) Facing=Quaternion.LookRotation(at-guestStart);
                        yield return null;
                    }
                    Walking=false;
                    Guest.position=at;
                    float duration=slide?Mathf.Clamp(slide.PathLength/4,2,8):3;
                    for(float t=0;t<duration;t+=Time.unscaledDeltaTime)
                    {
                        if(!spot || !spot.isActiveAndEnabled)yield break;
                        if(slide)
                        {
                            float u=t/duration;
                            Guest.position=slide.Point(u);
                            Facing=Quaternion.LookRotation(slide.Tangent(u));
                            Hips=Guest.position+Facing*Vector3.up*.16f;
                        }
                        else if(seat)
                        {
                            Facing=seat.RiderRotation;
                            if(seat.Motion==WalkMotion.Lie || seat.Motion==WalkMotion.Recline)
                            {
                                Facing*=Quaternion.Euler(-90,0,0);
                                Guest.position=seat.RiderHips-Facing*Vector3.up*.76f;
                            }
                            else Hips=seat.RiderHips;
                        }
                        yield return null;
                    }
                    success=spot && spot.Matches(target);
                }
                else
                {
                    if(framing!=null)yield return Compose();
                    yield return new WaitForEndOfFrame();
                    captured=album.Capture(framing?.id);
                }
                if(Guest!=null && success && spot && spot.Matches(target) && game.data.Follower==Guest)
                {
                    var island=game.data;
                    var offer=SeasonCatalog.Current.Find(Guest.visit);
                    thanks=GuestUnlocks.Names(offer?.Thanks(),island.season);
                    if(!GuestWish.CompleteExperience(island,Guest,target))yield break;
                    game.RollEcho();
                    if(target=="sunset")
                    {
                        Stage("心愿完成 · 无人岛");
                        stop.text="返航";
                        land.text="下船登岛";
                        land.style.display=DisplayStyle.Flex;
                        game.ShoreUIFeature.Toast(string.IsNullOrEmpty(thanks)?"心愿完成":"心愿谢礼 · "+thanks);
                        // Both choices restore the guest to the hotel. Disembarking keeps the player here.
                        while(Active)yield return null;
                    }
                }
            }
            finally { Restore(); }
            if(idea!=null && captured)game.desk.OpenIdea(idea.id);
            else if(target is "snapshot" or "idea")game.ShoreUIFeature.Toast(captured?"已收入相册":"保存失败，请检查相册空间");
            else if(success)game.ShoreUIFeature.Toast(string.IsNullOrEmpty(thanks)?"心愿完成":"心愿谢礼 · "+thanks);
        }

        public void Cancel()
        {
            if(!Active)return;
            if(routine!=null)game.StopCoroutine(routine);
            Restore();
        }
        void Restore()
        {
            if(!Active)return;
            Active=false;LightHour=null;
            routine=null;
            cruise?.Dispose();cruise=null;
            if(Guest!=null)
            {
                Guest.position=guestStart;
                if(game.data.Follower==Guest)game.GetComponent<GuestController>()?.StayFor(Guest)?.PauseWish();
            }
            framing=null;Guest=null;spot=null;Hips=null;Walking=false;
            if(game.actor)game.actor.SetPositionAndRotation(player.position,player.rotation);
            if(game.walker)game.walker.enabled=controller;
            if(game.eye)game.eye.transform.SetPositionAndRotation(eye.position,eye.rotation);
            bar.style.display=DisplayStyle.None;
            play.style.display=DisplayStyle.Flex;
            game.SyncPointer();
            game.Save();
        }

        public void Dispose()
        {
            Cancel();
            album.Dispose();
            if(bar==null)return;
            skip.clicked-=Skip;
            invite.clicked-=Confirm;
            stop.clicked-=Cancel;
            land.clicked-=Disembark;
        }
    }
}
