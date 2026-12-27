using System;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using PearlTide.Presentation;
using Cursor=UnityEngine.Cursor;
using System.IO;
using UnityEngine;

namespace PearlResort
{
    [RequireComponent(typeof(IslandClock), typeof(GuestController), typeof(LagoonRenderer))]
    [RequireComponent(typeof(IslandControls), typeof(BrushAction), typeof(IslandHud))]
    [RequireComponent(typeof(SwimAnimator))]
    public class IslandPlay : MonoBehaviour, PearlTide.Presentation.IShoreLife, PearlTide.Presentation.IShorePlan, PearlTide.Presentation.IShoreRewards, PearlTide.Presentation.IShoalStock, IShoreAlbum, IGardenStock
    {
        ShoreReefViewController _reefViewFeature;
        internal ShoreReefViewController ReefViewFeature => _reefViewFeature ??= new ShoreReefViewController(this);
        ShoreBackpackController _backpackFeature;
        internal ShoreBackpackController BackpackFeature => _backpackFeature ??= new ShoreBackpackController(this);
        ShoreFirstLandingController _firstLandingFeature;
        internal ShoreFirstLandingController FirstLandingFeature => _firstLandingFeature ??= new ShoreFirstLandingController(this);
        ShoreIslandGuideController _islandGuideFeature;
        internal ShoreIslandGuideController IslandGuideFeature => _islandGuideFeature ??= new ShoreIslandGuideController(this);
        ShoreIslandHudController _islandHudFeature;
        internal ShoreIslandHudController IslandHudFeature => _islandHudFeature ??= new ShoreIslandHudController(this);
        ShorePickupFeedController _pickupFeedFeature;
        internal ShorePickupFeedController PickupFeedFeature => _pickupFeedFeature ??= new ShorePickupFeedController(this);
        ShoreReefUIController _reefUIFeature;
        internal ShoreReefUIController ReefUIFeature => _reefUIFeature ??= new ShoreReefUIController(this);
        ShoreUIController _shoreUIFeature;
        internal ShoreUIController ShoreUIFeature => _shoreUIFeature ??= new ShoreUIController(this);
        ShoreDiveController _diveFeature;
        internal ShoreDiveController DiveFeature => _diveFeature ??= new ShoreDiveController(this);
        ShoreFootpathController _footpathFeature;
        internal ShoreFootpathController FootpathFeature => _footpathFeature ??= new ShoreFootpathController(this);
        ShoreSeatInteractionController _seatInteractionFeature;
        internal ShoreSeatInteractionController SeatInteractionFeature => _seatInteractionFeature ??= new ShoreSeatInteractionController(this);
        ShoreSlideInteractionController _slideInteractionFeature;
        internal ShoreSlideInteractionController SlideInteractionFeature => _slideInteractionFeature ??= new ShoreSlideInteractionController(this);
        ShoreSwimmerController _swimmerFeature;
        internal ShoreSwimmerController SwimmerFeature => _swimmerFeature ??= new ShoreSwimmerController(this);
        ShorePlayLoopController _playLoopFeature;
        internal ShorePlayLoopController PlayLoopFeature => _playLoopFeature ??= new ShorePlayLoopController(this);
        ShoreGridController _gridFeature;
        internal ShoreGridController GridFeature => _gridFeature ??= new ShoreGridController(this);
        ShoreMeadowController _meadowFeature;
        internal ShoreMeadowController MeadowFeature => _meadowFeature ??= new ShoreMeadowController(this);
        ShoreWorldController _shoreWorldFeature;
        internal ShoreWorldController ShoreWorldFeature => _shoreWorldFeature ??= new ShoreWorldController(this);
        internal Transform land;
        Vector3 landing;
        string savePath;
        bool away;
        readonly PearlTide.Presentation.ShoreContact shoreContact=new();
        internal BodyTransition bodyTransition;
        SwimAnimator swimAnimator;

        internal void BlendMotion(float seconds,float lift=0)
        {
            bodyTransition.Begin(seconds,lift);
            view.BlendFromCurrent(seconds);
        }

        void LateUpdate()
        {
            if(OnOuting){shoreContact.Release();return;}
            if(Paddling){shoreContact.Release();Kayak.Pose();bodyTransition.Apply();return;}
            if(!Ready || !actor || !actor.gameObject.activeInHierarchy)
            {
                shoreContact.Release();
                return;
            }
            if(UsingFacility)SeatInteractionFeature.PoseOnSeat();
            if(!climbing)swimAnimator.Present();
            bodyTransition.Apply();
            if(UsingFacility||climbing){shoreContact.Release();return;}
            // The swimming root rotates around the hips and is not a contact point.
            shoreContact.Present(actor,diving ? SwimCenter : actor.position,
                !diving && jumpHeight<=0, diving, actor.up, true);
        }

        string shoreName;
        internal System.Action renovate;
        public System.Action<string> Navigate {get;set;}
        System.Action<string> submit;
        internal void OpenBuildCatalog(Kind kind) => renovate?.Invoke();
    internal void OpenBlueprint(string key) => submit?.Invoke(key);
        public bool GuidingOpening=>initialized && data.Level==1 &&
            ((data.trackedQuest=="opening" && data.opening.Status==OpeningQuest.Stage.Active) ||
             (data.opening.Completed && !data.facilities.Available));
        PearlTide.Presentation.ShoreService[] services;
        public void ReceiveServices(PearlTide.Presentation.ShoreService[] points)
        {
            services=points;
            if(initialized)
            {
                data.facilities.RefreshServices(points);
                planting.Sync();
                data.Ideas.Refresh();
            }
        }
        public bool Started => initialized;
        public bool Occupied => Paddling || OnOuting || !initialized || Leading || modal || Scrubbing || diving || UsingFacility;
        public int Stays => data?.visits ?? 0;
        public Func<IEnumerable<ShorePicture>> Pictures {internal get;set;}
        public int SchoolCapacity(int species)=>creative?12:data?.season?.schoolStock[species]??0;
        public bool AllowsConstruction(string key) =>
            creative || data?.season==null || SeasonCatalog.Current.Unlocks.Allows(data.season,key);
        public bool Opened => data!=null && data.Level>=2 && data.opening.Completed;
        public Vector3 Position => diving?diver:actor ? actor.position : landing;
        public Vector3 LimitExploration(Vector3 point)
        {
            if(Outings==null)return point;
            var waters=Outings.Waters;
            var center=waters.center;
            center.y=point.y;
            return center+Vector3.ClampMagnitude(point-center,waters.Reach);
        }
        bool creative;
        public void Arrive(Transform environment, Camera camera,Vector3 entry,string file,string title,System.Action build,System.Action<string> prepare,bool creative=false)
        {
            this.creative=creative;
            land=environment; eye=camera; landing=entry;savePath=file;renovate=build;shoreName=title;submit=prepare;
            MeshCollider main=null;
            float size=0;
            foreach(var candidate in land.GetComponentsInChildren<MeshCollider>())
            {
                var s=candidate.bounds.size;
                if(!candidate.isTrigger && s.x*s.z>size)
                {size=s.x*s.z;main=candidate;}
            }
            beach=new ShoreTerrain(main,land.GetComponentsInChildren<ShorePatch>());
        }
        public void Suspend(bool state)
        {
            if(away==state)return;
            if(state && initialized)planting.Editing();
            if(state){Deck.Release();Kayak?.Recall();Outings?.Cancel();}
            if(state && UsingFacility)SeatInteractionFeature.StandUp();
            away=state;
            if(state){shoreContact.Release();bodyTransition?.Clear();}
            if(!initialized)return;
            ui.style.display=state?UnityEngine.UIElements.DisplayStyle.None:UnityEngine.UIElements.DisplayStyle.Flex;
            actor.gameObject.SetActive(!state);
            if(state)
            {
                Save();
                UnityEngine.Cursor.lockState=CursorLockMode.None;
                UnityEngine.Cursor.visible=true;
            }
            else {RefreshBelt();if(diving)SwimmerFeature.SwimView();else PlayLoopFeature.CameraPose(true);SyncPointer();}
        }
        public void Leave(){Kayak?.Recall();Outings?.Cancel(); Save();gameObject.SetActive(false);Destroy(gameObject);}
        internal bool Ready => initialized && !away && isActiveAndEnabled;
        internal bool SimulationPaused => PauseSimulation || OnOuting;
        internal bool InWater => diving;
        internal bool Submerged => submerged;
        internal Vector3 Feet => actor.position;
        internal bool BlockMovement => modal || Scrubbing;
        internal bool PanelOpen => modal;
        internal bool BagVisible => bagOpen;
        internal bool OnDivePlacement => PlacingUnderwater;
        internal Vector3 SwimmerPosition => SwimCenter;
        internal bool Busy => Scrubbing || OnOuting;
        internal bool MenuVisible => pointerMode && !modal && !Scrubbing && !OnOuting;
        internal void TogglePointer() { pointerMode=!pointerMode; SyncPointer(); }
        public Design[] designs;
        public GameObject player, visitor, sprout;
        public Camera eye;
        internal ShoreTerrain beach;
        public Light sun;
        public Renderer ocean;
        public Texture2D shoreline;
        public Material solid;
        public TextAsset copy;
        public Mesh[] reefMeshes;
        public Material[] reefMaterials;
        public Sprite[] coralIcons;
        public Texture2D[] icons;
        [SerializeField] Texture2D slideIcon;
        internal void DrawReef(Reef r,bool previewOnly=false)
        {
            r.PrepareSlots();
            if(r.view)Destroy(r.view);
            var root=new GameObject(r.stage.ToString()).transform;
            root.SetParent(transform);r.view=root.gameObject;
            root.SetPositionAndRotation(r.pos,Quaternion.Euler(0,r.yaw,0));
            var rand=new System.Random(r.seed);
            float R()=>(float)rand.NextDouble();
            foreach(var slot in r.plugs)slot.patch=null;
            if(r.stage==ReefStage.Loose)
            {
                int sample=r.stock[0];
                int species=sample/4;
                var piece=ReefViewFeature.Sculpture(root,7+species,sample%4,Vector3.zero,Vector3.one,r.seed%360);
                var tr=piece.transform;
                tr.localRotation*=Quaternion.Euler(0,0,species is 1 or 2 or 3?12:64);
                var size=piece.bounds.size;
                tr.localScale=Vector3.one*(.19f/Mathf.Max(size.x,Mathf.Max(size.y,size.z)));
                var box=piece.bounds;
                tr.position+=r.pos-box.center+Vector3.up*(box.extents.y-.008f);
                Collectible.Attach(root.gameObject,r,null);
                return;
            }
            bool rack=r.stage==ReefStage.Nursery;
            if(rack)
            {
                for(int j=-1;j<=1;j+=2)for(int i=-1;i<=1;i+=2)
                {
                    var foot=new Vector3(i*1.05f,.015f,j*.76f);
                    ShoreWorldFeature.Shape(root,foot,new Vector3(.07f,1.33f,.07f),"38605F");
                }
                for(int edge=-1;edge<=1;edge+=2)
                {
                    ShoreWorldFeature.Shape(root,new Vector3(0,.58f,edge*.78f),new Vector3(2.25f,.08f,.08f),"287377");
                    ShoreWorldFeature.Shape(root,new Vector3(edge*1.09f,.58f,0),new Vector3(.08f,.08f,1.6f),"287377");
                }
                for(int j=-6;j<=6;j++)
                    ShoreWorldFeature.Shape(root,new Vector3(0,.57f,j*.13f),new Vector3(2.21f,.024f,.024f),"BADBD2");
                for(int i=-8;i<=8;i++)
                    ShoreWorldFeature.Shape(root,new Vector3(i*.134f,.559f,0),new Vector3(.024f,.024f,1.57f),"559A95");
            }
            else if(r.stage==ReefStage.Base)
                ReefViewFeature.Sculpture(root,6,4,new Vector3(0,-.08f,0),new Vector3(1.45f,.89f,1.37f),r.seed%360);
            if(rack)
            {
                for(int i=0;i<r.Capacity;i++)
                {
                    var at=new Vector3((i%4-1.5f)*.53f,.615f,(i/4-.5f)*.93f);
                    ShoreWorldFeature.Shape(root,at,new Vector3(.27f,.04f,.27f),"D7BC91",PrimitiveType.Cylinder);
                    var plug=r.plugs.Find(p=>p.cell==i);
                    if(plug==null)continue;
                    plug.surface=ReefViewFeature.Sculpture(root,(plug.days==0?7:0)+plug.value/4,plug.value%4,at+Vector3.up*.04f,Vector3.one*(.23f+.107f*plug.days),i*76);
                    ReefViewFeature.Highlight(plug.surface,false,plug.days>=2);
                }
                if(!previewOnly)AlgaePatch.Attach(r,Garden);
                return;
            }
            if(r.stage==ReefStage.Base)
            {
                for(int i=0;i<4;i++)
                {
                    var pos=new Vector3(i%2==0?-.34f:.34f,rack?.62f:.32f,i<2?-.25f:.25f);
                    ShoreWorldFeature.Shape(root,pos,new Vector3(.28f,.044f,.28f),"D4C6A0",PrimitiveType.Cylinder);
                    if(i<r.stock.Count)
                    {
                        var coral=ReefViewFeature.Sculpture(root,r.stock[i]/4,r.stock[i]%4,pos,
                            Vector3.one*(.5f+.12f*r.age),R()*360);
                        r.plugs[i].surface=coral;
                        ReefViewFeature.Highlight(coral,false,r.Mature);
                    }
                }
            }
            else
            {

                var part=ColonyLayout.Compose(r);
                var palette=new ColonyPalette(r);
                var coral=ReefViewFeature.Sculpture(root,(int)part.mesh,palette.Dye(0),Vector3.zero,part.size,0,part.Surface,palette);
                coral.transform.localRotation=part.rotation;
                ReefViewFeature.Highlight(coral,false,r.Mature);
                root.localScale=Vector3.one*r.Growth;
                if(!previewOnly)
                {
                    var collider=coral.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh=part.Surface;
                    foreach(var slot in r.plugs){slot.surface=coral;slot.picking=collider;}
                }
            }
            if(!previewOnly)AlgaePatch.Attach(r,Garden);
        }
        [Serializable] internal class KitWords
        {
            public string title,slot;
            public string[] names,usage;
        }
        internal const int PageSize=Hotbar.PageSize;
        internal Hotbar Belt=>data.hotbar;
        internal Item held=>Belt.active<0?Item.Empty:Belt.slots[Belt.active];
        internal bool bagOpen;
        internal int bagPage;
        internal int source=-1,hover=-1;
        internal Item chosen=>source<0?Item.Empty:Belt.At(source);
        internal readonly Cell[] quick=new Cell[Hotbar.Size],bindings=new Cell[Hotbar.Size],storage=new Cell[PageSize];

        internal sealed class Cell
        {
            public readonly VisualElement root;
            readonly VisualElement art;
            readonly Label stack;
            readonly IslandPlay game;
            public Item item;
            int number=int.MinValue;
            public Cell(IslandPlay game,VisualElement root)
            {
                this.game=game;this.root=root;
                art=root.Q(className:"toolArt");
                stack=root.Q<Label>(className:"stack");
                art.generateVisualContent+=ctx=>game.BackpackFeature.DrawStack(ctx,item);
            }
            public void Display(Item value,bool selected)
            {
                root.EnableInClassList("held",selected);
                int count=game.BackpackFeature.Quantity(value);
                if(value==item&&count==number)return;
                item=value;number=count;
                stack.text=count<0?"":count.ToString();
                art.style.opacity=count==0?.38f:1;
                game.BackpackFeature.SetStackImage(art,item);
                root.tooltip=item==Item.Empty?"":game.BackpackFeature.ItemName(item);
                art.MarkDirtyRepaint();
            }
        }

        internal static readonly Color32[] pigmentDots={new(231,121,113,255),new(158,114,196,255),
            new(237,175,51,255),new(48,177,149,255)};
        internal void RefreshBelt()
        {
            for(int i=0;i<quick.Length;i++)quick[i].Display(Belt.slots[i],i==Belt.active);
        }
        internal void OpenBag(Item focus=Item.Empty)
        {
            if(modal)return;
            modal=bagOpen=true;SyncPointer();ShoreUIFeature.Show("pack",true);ShoreUIFeature.Show("foot",false);
            ShoreUIFeature.Show("act",false);ShoreUIFeature.Show("reticle",false);
            Belt.Sync(BackpackFeature.Quantity);
            hover=source=-1;
            if(focus!=Item.Empty)
            {
                int index=Array.IndexOf(Belt.pack,focus);
                if(index>=0){bagPage=index/PageSize;source=Hotbar.Size+index;}
                else source=Array.IndexOf(Belt.slots,focus);
            }
            BackpackFeature.UpdatePack();
        }
        internal int Pages=>Belt.VisiblePages;
        internal void BagKeys(in PlayerInputFrame input)
        {
            if(input.Cancel||input.Inventory){BackpackFeature.CloseBag();return;}
            int slot=input.Slot;
            if(slot<0)return;
            if(source<0&&hover>=0)
            {
                if(Belt.At(hover)==Item.Empty){source=slot;BackpackFeature.Assign(hover);return;}
                source=hover;
            }
            if(source>=0)BackpackFeature.Assign(slot);
        }
        internal void ToolInput(in PlayerInputFrame input)
        {
            if(input.Slot>=0)BackpackFeature.SelectItem(input.Slot);
            else if(Looking && input.Scroll!=0 && !input.ControlHeld && !ChoosingInteraction)
                BackpackFeature.SelectItem(Belt.active<0?(input.Scroll>0?Hotbar.Size-1:0):(Belt.active+Hotbar.Size+(input.Scroll>0?-1:1))%Hotbar.Size);
        }
        internal bool familyCall;
        internal bool StartingBeach=>System.IO.Path.GetFileNameWithoutExtension(savePath)=="crescent";

        internal enum Step { None, Walk, Use, Cast, Build, Sleep, Book, Wish, Island, Sell, Sailing }
        internal Step next;
        internal Plot goal;
        internal Kind plan;
        internal float placedUntil;
        internal Vector3 lastPlaced;
        internal void Guide()
        {
            goal=null;
            ShoreUIFeature.Show("marker",false);
            if(Leading)
            {
                var follower=data.Follower;
                var visit=SeasonCatalog.Current.Find(follower.visit);
                IslandGuideFeature.Suggest(follower.name+" · 跟随中",visit==null?"到目标旁选择「邀请」":desk.GuestStep(follower,visit));
                return;
            }
            if(data.opening.Completed&&data.Level<2)
            {
                IslandGuideFeature.Suggest(words.desk.upgrade,"完成种植与开业检查",Step.Island,words.desk.sections[4]);
                return;
            }
            if(data.Level>=2)
            {
                var guest=data.bookings.Find(b=>b.id==data.trackedQuest && b.request)??data.Current;
                if(guest!=null && !guest.BeforeBoat(data.day,data.hour) && (guest.waiting || data.facilities.paths.Failed(guest)))
                {
                    IslandGuideFeature.Suggest(guest.name,words.desk.helpDesk,Step.Wish,words.desk.seeTask);
                    return;
                }
                foreach(var k in OpeningQuest.RequiredBuildings)
                    if(!data.facilities.Ready(k)){IslandGuideFeature.Recommend(k,words.desk.restore);return;}
                if(guest!=null && guest.phase<Stay.Finished && SeasonCatalog.Current.Find(guest.visit) is VisitOffer offer)
                {
                    bool chart=guest.request && Array.IndexOf(FishingWaters.Shows,offer.target)>=0 && Outings.Preparation(offer.target)!=null;
                    IslandGuideFeature.Suggest(guest.name+" · "+offer.title,desk.GuestStep(guest,offer),
                        chart?Step.Sailing:Step.Wish,chart?"规划航线":words.desk.seeTask);
                }
                else if(data.stay==Stay.Empty)IslandGuideFeature.Suggest(words.ready,words.guest,Step.Book,words.book);
                else if(data.stay==Stay.InRoom)IslandGuideFeature.Suggest(guest.name,Status,Step.Wish,words.wish);
                else if(data.stay==Stay.Finished&&data.Find(Kind.Home)!=null)IslandGuideFeature.Suggest(guest.name,Status,Step.Sleep,words.rest);
                else IslandGuideFeature.Suggest(words.stay,Status,Step.Book,words.book);
                return;
            }
            if(data.opening.Status==OpeningQuest.Stage.Ready)
            {
                IslandGuideFeature.Suggest(words.desk.openingTitle,words.desk.reviewReady,Step.Wish,words.desk.seeTask);
                return;
            }
            if(data.opening.Status==OpeningQuest.Stage.Offered)
            {
                IslandGuideFeature.Suggest(words.desk.openingTitle,words.desk.brief,Step.Wish,words.desk.seeTask);
                return;
            }
            IslandGuideFeature.Suggest(words.desk.openingTitle,words.desk.brief,Step.Wish,words.desk.seeTask);
        }
        internal void FollowGuide()
        {
            if(Leading||modal)return;
            if(data.Level<2){ShoreUIFeature.Panel(3);return;}
            Guide();
            switch(next)
            {
                case Step.Walk: FootpathFeature.WalkTo(goal.position,1.3f);break;
                case Step.Use:
                    route?.Clear();destination=actor.position;
                    if(goal.Plant&&!goal.Mature&&held!=Item.Can){OpenBag(Item.Can);break;}
                    if(goal.kind==Kind.Shell||goal.kind==Kind.Home||goal.Plant&&goal.Mature)
                        FootpathFeature.WalkTo(goal.position,1.1f);
                    else PlayLoopFeature.UsePlot(goal);
                    break;
                case Step.Build: OpenBuildCatalog(plan);break;
                case Step.Cast:  if(held==Item.Rod)PlayLoopFeature.Fish();else OpenBag(Item.Rod);break;
                case Step.Book: ShoreUIFeature.Panel(2);break;
                case Step.Island: ShoreUIFeature.Panel(0);break;
                case Step.Sailing: ShoreUIFeature.Panel(0);desk.OpenSeasonTab(1);break;
                case Step.Wish: ShoreUIFeature.Panel(3);break;
                case Step.Sell: OpenBag();break;
                case Step.Sleep: FootpathFeature.WalkTo(data.Find(Kind.Home).position,1.05f);break;
            }
        }
        internal bool WatchEquipped => held==Item.Watch && Looking;
        internal static bool TouchMode => PearlTide.Presentation.IslandPointer.Mobile;

        internal bool NurseryGuide => data.Level==1 && data.opening.Completed && diving && !Scrubbing && !Leading && !climbing && !Paddling && !OnOuting;
        internal bool CanTapBag => !Leading && TouchMode && !modal && !Scrubbing && !UsingFacility && !MenuVisible;

        internal void ReadWatch(in PlayerInputFrame input)
        {
            ShoreUIFeature.Show("pocketWatch",input.Watch);
            if(!input.Watch)return;
            IslandHudFeature.AdjustWatch(input.WatchScroll);
            ui.Q("watchHour").style.rotate=new Rotate(Angle.Degrees(data.hour*30));
            ui.Q("watchMinute").style.rotate=new Rotate(Angle.Degrees(data.hour*360));
        }
        internal sealed class Pickup
        {
            public VisualElement row, icon;
            public Label caption, amount;
            public float received;
            public int count;
            public Gain kind;
            public Item coral;
        }
        internal Pickup[] feed;
        internal const float Hold=2.15f, Fade=.65f;

        internal void TickFeed()
        {
            foreach(var item in feed)
            {
                if(item.count==0)continue;
                float age=Time.unscaledTime-item.received;
                if(age<Hold)continue;
                item.row.style.opacity=1-Mathf.SmoothStep(0,1,(age-Hold)/Fade);
                if(age<Hold+Fade)continue;
                item.row.style.display=DisplayStyle.None;
                item.count=0;
            }
        }
        internal static void DrawEcho(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            pen.lineCap=LineCap.Round;
            for(int i=0;i<3;i++)
            {
                pen.strokeColor=Color.Lerp(new Color32(29,99,139,255),new Color32(38,183,173,255),i*.5f);
                pen.lineWidth=3;
                float y=10+i*6;
                pen.BeginPath();pen.MoveTo(new Vector2(7,y));
                pen.BezierCurveTo(new Vector2(14,y-8),new Vector2(21,y+8),new Vector2(29,y));
                pen.Stroke();
            }
        }
        internal static void DrawConch(MeshGenerationContext ctx)=>Spiral(ctx,new Color32(25,143,140,255));
        internal static void DrawUniversal(MeshGenerationContext ctx)=>Spiral(ctx,new Color32(193,109,27,255));
        static void Spiral(MeshGenerationContext ctx,Color ink)
        {
            var pen=ctx.painter2D;
            pen.lineCap=LineCap.Round;
            pen.strokeColor=ink;pen.lineWidth=3;
            pen.BeginPath();pen.MoveTo(new Vector2(18,16));
            for(int i=1;i<=60;i++)
            {
                float a=i*.21f;
                pen.LineTo(new Vector2(18,16)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(i*.2f));
            }
            pen.Stroke();
        }
        internal static void DrawShell(MeshGenerationContext context)
        {
            var p=context.painter2D;
            p.lineWidth=1.3f;
            p.strokeColor=new Color(.67f,.3f,.17f);
            for(int i=-2;i<=2;i++)
            {
                var a=new Vector2(18+i*6,6+i*i*1.7f);
                p.fillColor=i%2==0?new Color(1,.67f,.45f):new Color(1,.84f,.64f);
                p.BeginPath();
                p.MoveTo(new Vector2(18+i*1.5f,26));
                p.LineTo(a+new Vector2(-3,0));
                p.BezierCurveTo(a+new Vector2(-3,-5),a+new Vector2(3,-5),a+new Vector2(3,0));
                p.ClosePath();p.Fill();p.Stroke();
            }
        }
        [Serializable] public class ReefWords
        {
            public string[] species,colors,forms,land,water,stages;
            public string supported,shore,blocked,only,brush,picked,born,loose,dive,landBack,plant,clear,gather,move,put,
                diveHint,zone,bag,pieces,young,waiting,clean,empty,ready,tomorrow,place,search,full,none,inspect,swimHint,swim,swimTip,surface;
        }
        internal ReefWords reefText;

        internal GameObject heldObject;
        internal void WarnSupported()=>ShoreUIFeature.Toast(reefText.supported);
        internal CoralIndicators indicators;

        internal void ReportGrowth(Reef site)
        {
            if(site.stage==ReefStage.Colony)ShoreUIFeature.Toast(string.Format(words.formed,ReefUIFeature.NameOf(site)));
            else if(site.cleaned==Garden.dawn)ShoreUIFeature.Toast(string.Format(words.reefDay,site.age));
        }

        internal void PresentCoralIndicators()
        {
            bool active=submerged&&!modal&&!MenuVisible;
            bool harvesting=active&&held==Item.Tongs;
            bool brushing=active&&held==Item.Brush;
            string caption="";
            if(harvesting)
                caption=aimedPlug==null||target==null?words.canPick:target.Rack?
                    ReefUIFeature.Species(aimedPlug.value):ReefUIFeature.NameOf(target);
            else if(brushing&&target!=null&&!target.Rack)
                caption=reefText.clear+"   "+target.CleanCount(Garden.dawn)+" / "+target.PartCount;
            indicators.Present(eye,beach,diver,Garden,aimedPlug,harvesting,brushing,Scrubbing,brush.Progress,caption);
        }
        internal void DiveHud(bool placing)
        {
            if(Leading){ShoreUIFeature.Show("act",false);ShoreUIFeature.Show("reticle",false);return;}

            if(!submerged)
            {
                if(CanLaunch&&!MenuVisible)Kayak.ShowAction();else ShoreUIFeature.Show("act",false);
                ShoreUIFeature.Show("notice",Time.unscaledTime<noticeUntil);
                ShoreUIFeature.Show("reticle",false);return;
            }
            ShoreUIFeature.Show("notice",Time.unscaledTime<noticeUntil);
            if(Scrubbing)return;
            bool found=target!=null&&!placing;
            if(!placing&&(held==Item.Brush||held==Item.Tongs))
            {
                bool ready=found&&aimedPlug!=null;
                ShoreUIFeature.Show("act",ready);ui.Q("act").SetEnabled(ready);
                ShoreUIFeature.Label("act",held==Item.Brush?reefText.clear:found&&target.Rack?reefText.gather:words.holdReef);
                ShoreUIFeature.Show("reticle",true);
                return;
            }
            bool usable=found&&(held==Item.Tongs||target.Rack||target.Dirty(Garden.dawn)||
                target.stage==ReefStage.Base&&target.Count<target.Capacity);
            ShoreUIFeature.Show("act",placing||usable);ui.Q("act").SetEnabled(true);
            ShoreUIFeature.Label("act",placing?"建造 · "+BackpackFeature.ItemName(held):held==Item.Tongs?reefText.move:
                found&&target.Rack&&(target.Dirty(Garden.dawn)||!target.Mature&&target.Count==target.Capacity)?reefText.inspect:found?ReefUIFeature.Progress(target):"");
            ShoreUIFeature.Show("reticle",true);
        }
        internal BrushAction brush;
        internal bool Scrubbing => brush && brush.Active;

        internal void CollectReef(Reef site,Plug plug)
        {
            AimPlug(null);
            if(site.Rack)
            {
                if(!Garden.Harvest(site,plug))return;
                RollEcho();
                PlayLoopFeature.Receive(Gain.Coral,coral:Item.Young+plug.value);
                DrawReef(site);
            }
            else
            {
                if(site.fixtureStock>=(int)Item.Reef){ShoreUIFeature.Toast("在建造模式拆除即可收回珊瑚");return;}
                if(!Garden.Store(site))return;
                if(site.fixtureStock==(int)Item.Rock)
                {
                    var stone=Garden.Add(ReefStage.Base,site.pos,Garden.dawn);
                    stone.fixture=site.fixture;stone.fixtureStock=site.fixtureStock;stone.yaw=site.yaw;
                    site.fixture=null;site.fixtureStock=0;
                    DrawReef(stone);
                }
                Destroy(site.view);site.view=null;
                PlayLoopFeature.Receive(Gain.Coral,coral:ReefStack.Key(site));
            }
            target=null;
            Save();
        }
        [Serializable] internal class GuestLines
        {
            public string arriving,preparing,ready,invited,eating,finished,leaving,lost,waiting;
        }
        [Serializable] internal class Words
        {
            public string landTab,seaTab,noSeeds,noCash,removeGuest,removePlant,refund,sleepTitle,backToRack,backToRock,hotelAction,watered,waterAction,harvested,gatherSeed,gatherPalm,dayLabel,readySeat,newWish,activeWish,endWish;
            public string formed,goalHeading,seaHeading,surfaceHeading,development,plantGoal,plantTip,plantSlot,plantHere,bagAction,buildGoal,buildAction,waterTip,waterNow,rodTip,castTip,firstShell;
            public string plantNow,reefDay,reefClean,canPick,holdReef,menu,collapse,help,hideHelp,pinGoal,unpinGoal,returnBooking,budget,mouseHelp,walkHelp,seaHelp;
            public string lowFunds,sell,cast,choose,walk,place,leave,pair,ready,book,afternoon,wish,rest,stay,fishing,wait,beach,shellHint,pick,fishHint,garden,water,waterHint,homeHint,night,rain,nightHint,pier,lobby,room,planted,bloom;
            public DeskWords desk;
            public ReefWords reef;
            public KitWords kit;
            public string[] gains;
            public GuestLines dialogue;
            public string wheel,talk,bye;
            public string bed,noPath,home,grow,launch,guest,request,controls,pointer,editing,sleep,seeds;
        }
        internal string GuestActivity(int state)=>words.desk.activities[state];
        internal Words words;

        internal IslandDesk desk;
        internal VisualElement ui;
        internal Action confirm;
        internal string Weather=>data.weather switch{0=>"晴",1=>"多云",_=>"雨"};
        internal static void DrawFish(MeshGenerationContext context)
        {
            var p=context.painter2D;
            p.fillColor=new Color(.12f,.45f,.46f);
            p.BeginPath();p.MoveTo(new Vector2(2,8));p.LineTo(new Vector2(9,13));
            p.BezierCurveTo(new Vector2(17,3),new Vector2(29,5),new Vector2(35,14));
            p.BezierCurveTo(new Vector2(28,24),new Vector2(17,25),new Vector2(9,16));
            p.LineTo(new Vector2(2,22));p.ClosePath();p.Fill();
            p.fillColor=Color.white;p.BeginPath();p.Arc(new Vector2(27,13),2,0,360);p.Fill();
        }
        internal sealed class InteractionRow
        {
            readonly VisualElement root,icon;
            readonly Label label;
            readonly Label key;
            object pressedTarget;
            object bound;
            bool showingStand;
            public InteractionRow(IslandPlay game,int index)
            {
                root=game.ui.Q("interaction"+index);
                label=root.Q<Label>(className:"interactionName");
                key=root.Q<Label>(className:"interactionKey");
                root.RegisterCallback<PointerDownEvent>(e=>pressedTarget=bound);
                root.RegisterCallback<PointerCancelEvent>(e=>pressedTarget=null);
                root.RegisterCallback<ClickEvent>(e=>{
                    // The nearby list can reorder while a finger is down.
                    if(PearlTide.Presentation.IslandPointer.Mobile && bound!=null && ReferenceEquals(pressedTarget,bound))
                        game.SwimmerFeature.ActivateNearby(bound);
                    pressedTarget=null;
                });
                icon=root.Q(className:"toolArt");
                root.style.display=DisplayStyle.None;
                icon.generateVisualContent+=ctx=>{
                    if(bound is Collectible item && item)
                    {
                        if(item.shell!=null&&item.shell.conch>0)DrawConch(ctx);
                        else game.BackpackFeature.DrawStack(ctx,item.Kind);
                    }
                    if(bound is Booking)
                    {
                        var pen=ctx.painter2D;
                        pen.fillColor=new Color32(57,163,151,255);
                        pen.BeginPath();pen.MoveTo(new Vector2(6,4));pen.LineTo(new Vector2(24,4));
                        pen.QuadraticCurveTo(new Vector2(29,4),new Vector2(29,9));
                        pen.LineTo(new Vector2(29,18));pen.QuadraticCurveTo(new Vector2(29,23),new Vector2(24,23));
                        pen.LineTo(new Vector2(14,23));pen.LineTo(new Vector2(6,29));pen.LineTo(new Vector2(7,23));
                        pen.QuadraticCurveTo(new Vector2(2,23),new Vector2(2,18));pen.LineTo(new Vector2(2,9));
                        pen.QuadraticCurveTo(new Vector2(2,4),new Vector2(6,4));pen.Fill();
                        pen.fillColor=Color.white;
                        for(int x=9;x<=21;x+=6){pen.BeginPath();pen.Arc(new Vector2(x,13),1.6f,0,360);pen.Fill();}
                    }
                };
            }

            public void Show(IslandPlay game,NearbyInteractions.Option option,bool focus)
            {
                var target=option.Target;
                bool touch=PearlTide.Presentation.IslandPointer.Mobile;
                var pick=touch?PickingMode.Position:PickingMode.Ignore;
                if(root.pickingMode!=pick)
                {
                    root.pickingMode=pick;
                    key.text=touch?"点":"F";
                }
                root.EnableInClassList("focused",focus);
                bool stand=option.seat && game.Seated;
                if(ReferenceEquals(bound,target) && stand==showingStand)return;
                showingStand=stand;
                bound=target;
                root.style.display=target==null?DisplayStyle.None:DisplayStyle.Flex;
                if(target==null)return;
                game.BackpackFeature.SetStackImage(icon,Item.Empty);
                if(game.Leading && option.spot){ label.text="邀请"; }
                else if(option.slide)
                {
                    label.text="滑下去";
                    icon.style.backgroundImage=game.slideIcon;
                }
                else if(option.seat)
                {
                    label.text=game.activeSeat?"起身":option.seat.Motion==PearlTide.Presentation.WalkMotion.Lie?"躺下":
                        option.seat is PearlTide.Presentation.CurveSeat sofa?"坐下  ·  "+sofa.SeatName:"坐下";
                    icon.style.backgroundImage=game.designs[(int)(option.seat.Motion==PearlTide.Presentation.WalkMotion.Lie?Kind.Chair:Kind.Dining)].icon;
                }
                else if(option.pickup)
                {
                    var item=option.pickup;
                    bool conch=item.shell!=null&&item.shell.conch>0;
                    label.text=conch?game.words.gains[(int)Gain.Conch]:game.BackpackFeature.ItemName(item.Kind);
                    game.BackpackFeature.SetStackImage(icon,item.Kind);
                }
                else if(option.guest!=null)
                    label.text=string.Format(game.words.talk,option.guest.name);
                else
                {
                    var kind=option.plot.kind;
                    label.text=kind is Kind.Home or Kind.Bed?"休息到明早 07:00":kind==Kind.Palm?game.words.gatherPalm:game.words.gatherSeed;
                    icon.style.backgroundImage=game.designs[(int)(kind==Kind.Home?Kind.Bed:kind)].icon;
                }
                icon.MarkDirtyRepaint();
            }
        }
        internal readonly InteractionRow[] interactionRows=new InteractionRow[4];
        internal int previousCount=-1,previousIndex=-1;
        internal void PresentNavigation()
        {
            bool open=MenuVisible;
            IslandHudFeature.UpdateTouchHud();
            var screen=ui.Q("screen");
            bool mobileHud=PearlTide.Presentation.IslandPointer.Mobile;
            screen.EnableInClassList("touchHud",mobileHud);
            screen.EnableInClassList("expanded",open);
            screen.EnableInClassList("covered",modal);
            desk.UpdateMessages(!open && !modal && !Leading && !Scrubbing && !Paddling && !OnOuting);
            ShoreUIFeature.Show("deskFrame",open||desk.Visible);
            ShoreUIFeature.Show("ferryMap",open&&!diving);
            ShoreUIFeature.Show("ideas",open&&!diving);
        ShoreUIFeature.Show("snapBook",open&&!diving);
            ShoreUIFeature.Show("visitSite",open&&!diving);
            ShoreUIFeature.Show("build",renovate != null && !Leading && !Scrubbing && !modal);
            ShoreUIFeature.Label("buildLabel",PearlTide.Presentation.IslandPointer.Mobile?"建造":"建造  B");
            bool track=!modal&&!open&&!Scrubbing;
            bool lesson=data.Level==1 && !modal && !diving;
            bool placing=lesson && GuidingOpening;
            ui.Q("build").EnableInClassList("lesson",placing);
            ui.Q("tasks").EnableInClassList("lesson",lesson && open && !data.opening.Completed && !placing);
            ui.Q("island").EnableInClassList("lesson",lesson && open && data.opening.Completed && !placing);
            if(track && data.Level<2 && (data.trackedQuest=="opening" || data.shellErrand || data.opening.Completed ||
                data.opening.Status==OpeningQuest.Stage.Offered))FirstLandingFeature.OpeningHint();
            else if(track && data.Level==2 && data.TrackedGuest==null && data.stay==Stay.Empty && data.nextGuest==0 && !diving)
            {
                ShoreUIFeature.Show("pinnedTask",true);
                ShoreUIFeature.Label("pinnedTitle","邀请第一位客人");
                ShoreUIFeature.Label("pinnedSteps","菜单 → 酒店 → 预约客人");
            }
            else desk.PresentTracking(track);
            if(data.Level>=2 && data.facilities.paths.recording==null)
            {
                ShoreUIFeature.Show("marker",false);
                if(track && !Leading && data.TrackedGuest is Booking visitor &&
                   !visitor.BeforeBoat(data.day,data.hour) && visitor.phase<=Stay.InRoom)
                    IslandGuideFeature.MarkTarget(visitor.position+Vector3.up*1.95f,visitor.name);
            }
            ShoreUIFeature.Show("depth",submerged);
            ShoreUIFeature.Show("menu",!Leading&&!Scrubbing);
            ShoreUIFeature.Show("tools",!Leading);

            ShoreUIFeature.Label("menu",open?words.collapse:PearlTide.Presentation.IslandPointer.Mobile?"菜单":words.menu);
            if(submerged)ShoreUIFeature.Label("depth",(-diver.y).ToString("0.0")+" m");
            ShoreUIFeature.Label("guideSection",words.goalHeading);
        }
        string Status=>data.stay switch{
            Stay.Sailing when data.Current.BeforeBoat(data.day,data.hour)=>string.Format(words.desk.arrivalTime,data.Current.arrival),
            Stay.Empty=>words.guest,
            Stay.InRoom=>Leading?"到目标旁选择「邀请」":data.request?"找客人说「跟我来」":data.Current.visit=="ordinary"?"度假中":words.newWish,
            Stay.Finished=>words.endWish,
            _=>words.desk.state[(int)data.stay]};
        internal void Refresh()
        {
            if(data.Level<2)ShoreUIFeature.Show("marker",false);
            ShoreUIFeature.Show("notice",Time.unscaledTime<noticeUntil);
            var paths=data.facilities.paths;
            if(paths.recording is Demonstration r)
            {
                ui.Q("marker").RemoveFromClassList("souvenir");
                bool started=r.line.Count>0;
                var target=started?r.to:r.from;
                var v=eye.WorldToViewportPoint(target+Vector3.up*1.2f);
                if(v.z<=0){v.x=1-v.x;v.y=0;}
                var mark=ui.Q("marker");
                mark.style.left=Mathf.Clamp(v.x*ui.contentRect.width-35,14,ui.contentRect.width-85);
                mark.style.top=Mathf.Clamp((1-v.y)*ui.contentRect.height-18,90,ui.contentRect.height-160);
                var place=desk.Destination(paths.teaching,r);
                mark.style.left=Mathf.Clamp(v.x*ui.contentRect.width-85,12,ui.contentRect.width-220);
                ShoreUIFeature.Label("marker",(started?place:words.desk.startPoint)+"  "+Mathf.CeilToInt(Distance(actor.position,target))+" m");
                ShoreUIFeature.Show("marker",true);
                ShoreUIFeature.Label("notice",started?string.Format(words.desk.walkEnd,paths.Remaining,place):string.Format(words.desk.walkStart,place));
                ShoreUIFeature.Show("notice",true);
            }
            else if(!modal&&!MenuVisible && data.Level<2 && !diving)FirstLandingFeature.MarkBeachGoal();
            if(Leading || TouchMode && (UsingFacility || MenuVisible)) { ShoreUIFeature.Show("act",false); return; }
            if(CanLaunch && !MenuVisible){Kayak.ShowAction();return;}
            ShoreUIFeature.Show("act",nearby!=null||held==Item.Rod||HandPlanting);
            if(HandPlanting)
            {
                ShoreUIFeature.Label("act",words.plantNow+"  "+BackpackFeature.ItemName(held));
                ui.Q("act").SetEnabled(true);return;
            }
            if(held==Item.Rod){ShoreUIFeature.Label("act",fishing>0?words.wait:words.cast);ui.Q("act").SetEnabled(fishing<=0);return;}
            if(nearby==null)return;
            string action=
                nearby.kind==Kind.Lobby?words.hotelAction:words.waterAction;
            ui.Q("act").SetEnabled(true);
            ShoreUIFeature.Label("act",(Looking&&!PearlTide.Presentation.IslandPointer.Mobile?"左键    ":"")+action);
        }
        internal void Close(){
            if(familyCall)
            {
                familyCall=false;
                ShoreUIFeature.Label("close","关闭");
                ui.Q("shade").RemoveFromClassList("family");
                ShoreUIFeature.Show("familyArt",false);
                Save();
            }
            if(bagOpen){BackpackFeature.CloseBag();return;}modal=false;desk.Hide();ShoreUIFeature.Show("shade",false);confirm=null;
            SyncPointer();
            ui.Q("shade").RemoveFromClassList("talking");ShoreUIFeature.Show("speech",false);
            ui.Q("sheet").RemoveFromClassList("reefSheet");ShoreUIFeature.Show("nursery",false);ShoreUIFeature.Show("content",true);
        }
        internal ReefGarden Garden=>data.reef;
        internal bool diving,submerged;
        internal const float SwimEntry=1.2f,SwimExit=.95f;
        internal float divePitch,diveYaw;
        internal Vector3 diver;
        internal Reef target;
        Reef aimedSite;
        internal Plug aimedPlug;

        internal void AimPlug(Plug next)
        {
            if(aimedPlug==next)return;
            if(aimedPlug!=null&&aimedPlug.surface)DiveFeature.PaintTarget(aimedSite,aimedPlug,false);
            aimedPlug=next;
            aimedSite=next!=null?target:null;
            if(next!=null)DiveFeature.PaintTarget(target,next,true);
        }

        internal int ReefDay=>simulation.ReefDay;
        internal void Dive()
        {
            if(modal||climbing)return;
            if(!diving){ShoreUIFeature.Toast(reefText.shore);return;}
            if(submerged)DiveFeature.SurfaceSwim();
            else DiveFeature.Submerge();
        }
        internal PearlTide.Presentation.WalkLadder climbing;
        internal void DiveTick(in PlayerInputFrame input,float dt)
        {
            if(Looking)
            {
                diveYaw+=input.Look.x*ResortView.Sensitivity;
                divePitch=Mathf.Clamp(divePitch-input.Look.y*ResortView.Sensitivity,-83,83);
            }
            if(DiveFeature.ClimbFromWater(input.Movement,dt))return;
            view.SwimMotion(input.Movement.magnitude,dt);
            DiveFeature.Swim(input.Movement,input.Ascend,Mathf.Min(.24f,dt*(input.Sprint?4.7f:2.45f)));
            if(!diving)return;
            if(Leading){SwimmerFeature.SwimView();return;}
            bool use=Looking&&input.Primary;
            SwimmerFeature.SwimView();
            if(!submerged)
            {
                if(use)DiveFeature.DiveAction();
                return;
            }
            var ray=eye.ViewportPointToRay(new Vector3(.5f,.5f));
            DiveFeature.AimReef(ray);
            if(use)DiveFeature.DiveAction();
        }
        internal void StartHeldLift()
        {
            if(submerged&&!modal&&held==Item.Tongs&&target!=null&&!target.Rack)
                brush.Begin(target,aimedPlug,true);
        }
        internal Stack<Vector3> route;
        internal WalkSeat activeSeat;
        internal Vector3 seatEntry;
        internal Quaternion entryRotation;
        internal bool Seated=>!ReferenceEquals(activeSeat,null);
        internal bool Lying=>activeSeat && activeSeat.Motion==WalkMotion.Lie;
        internal bool UsingFacility=>Seated || Sliding;
        internal Quaternion RiderFacing=>Sliding?slideFacing:activeSeat.RiderRotation;
        internal Vector3 RiderHips=>Sliding?actor.position+slideFacing*Vector3.up*.16f:activeSeat.RiderHips;

        internal void SeatInput(in PlayerInputFrame input)
        {
            if(!activeSeat || input.Interact || input.Jump || input.Cancel ||
               !activeSeat.ContinueSitting(range,Quaternion.Euler(0,yaw,0)*input.Movement,Time.deltaTime))
            {
                SeatInteractionFeature.StandUp();
                PlayLoopFeature.CameraPose();
                return;
            }
            if(input.Perspective)ChangeView();
            if(Application.isFocused)
            {
                yaw+=input.Look.x*ResortView.Sensitivity;
                tilt=Mathf.Clamp(tilt-input.Look.y*ResortView.Sensitivity,view.FirstPerson?-85:-48,82);
                if(!view.FirstPerson)zoom=Mathf.Clamp(zoom*Mathf.Exp(-input.Scroll/120*.12f),1.65f,16);
            }
            actor.position=activeSeat.UsePosition;
            PlayLoopFeature.CameraPose();
        }
        internal WalkSlide activeSlide;
        internal Quaternion slideFacing;
        internal float slideCooldown;
        internal float slideMountTime,slideStarts;
        internal bool Sliding=>!ReferenceEquals(activeSlide,null);

        internal bool AutoSlide()=>Looking && interactions.Entrance && SlideInteractionFeature.StartSlide(interactions.Entrance,true);

        internal void SlideInput(in PlayerInputFrame input)
        {
            if(!activeSlide || !activeSlide.RideActive(range))
            {
                SeatInteractionFeature.StandUp();
                PlayLoopFeature.CameraPose();
                return;
            }
            if(input.Perspective)ChangeView();
            // Settle at the lip before accelerating, especially when boarding from the deck.
            float dt=Mathf.Min(Time.deltaTime,Time.time-slideStarts);
            if(dt<=0){PlayLoopFeature.CameraPose();return;}
            bool complete=activeSlide.AdvanceRide(range,dt,out var point,out slideFacing);
            actor.position=point;
            yaw=Mathf.LerpAngle(yaw,slideFacing.eulerAngles.y,1-Mathf.Exp(-9*dt));
            if(!complete){PlayLoopFeature.CameraPose();return;}

            var direction=Vector3.ProjectOnPlane(slideFacing*Vector3.forward,Vector3.up).normalized;
            var exit=point+direction*.65f;
            var shore=seatEntry;
            if(direction.sqrMagnitude>.001f)entryRotation=Quaternion.LookRotation(direction);
            SeatInteractionFeature.StandUp(exit);
            float ground=ShoreWorldFeature.Ground(exit);
            if(exit.y<=0 && ground<=-SwimEntry)
            {
                DiveFeature.EnterWater(exit);
                lastShore=shore;
                SwimmerFeature.SwimView();
                return;
            }
            // An elevated outlet drops back into normal capsule movement.
            if(exit.y<ground)actor.position=destination=new Vector3(exit.x,ground,exit.z);
            verticalSpeed=-2;
            PlayLoopFeature.CameraPose();
        }
        internal Vector3 lastShore;
        internal PickupRange range;
        internal NearbyInteractions interactions;
        internal bool Leading => data?.Follower!=null;
        internal bool CanInteract => !Paddling && !OnOuting && !Scrubbing && !modal;
        bool ChoosingInteraction => interactions.Count > 1;

        internal void PresentInteractions()
        {
            range.transform.position=diving?SwimCenter:actor.position+Vector3.up*.55f;
            interactions.Refresh(actor.position,diving,submerged,CanInteract && !Sliding,activeSeat,eye,Time.time>=slideCooldown);
            ShoreUIFeature.DrawInteractions();
        }

        internal bool InteractionInput(in PlayerInputFrame input)
        {
            if(!CanInteract)return false;
            if(!input.ControlHeld)interactions.Scroll(input.Scroll);
            if(!input.Interact)return false;
            SwimmerFeature.ActivateNearby();
            return true;
        }

        internal Vector3 SwimCenter=>submerged?diver:new Vector3(diver.x,-.28f,diver.z);
        internal enum Gain { Shell, Fish, Seed, Coconut, Money, Echo, Conch, Universal, Coral }

        [SerializeField,Range(0,1)] float echoChance=.25f;
        internal void RollEcho()
        {
            if(echoChance<=0||UnityEngine.Random.value>echoChance)return;
            data.echoes++;
            PickupFeedFeature.ShowGain(Gain.Echo,1,Item.Empty);
        }

        internal Island data;
        internal float fishing,noticeUntil;
        internal IslandSimulation simulation;
        bool initialized;
        internal bool PlacingUnderwater => submerged && (held is Item.Rack or Item.Rock || held>=Item.Reef && held<Item.Kayak);
        bool PauseSimulation => modal;
        internal Vector3 destination;
        internal Plot nearby;
        internal bool modal;
        [HideInInspector] public bool testSession;
        [System.NonSerialized] public string trialSlot;
        string Slot=>trialSlot??savePath;
        internal string AlbumFolder => testSession || string.IsNullOrEmpty(Slot) ? null : Slot + ".album";
        internal IslandOutings Outings { get; private set; }
        internal void PrepareOutings(Vector3 start) => Outings = new IslandOutings(this,start);
        internal KayakRide Kayak {get;private set;}
        internal bool Paddling => Kayak!=null && Kayak.Active;
        internal bool CanLaunch => held==Item.Kayak && !Leading && !UsingFacility && !submerged && !climbing && !modal && !OnOuting && !Paddling;
        internal bool OnOuting => Outings != null && Outings.Active;
        void Start()
        {
            route=null;
            palms=new();
            paints=new();
            spawn=landing;
            pointerMode=modal=false;

            fishing=noticeUntil=0;
            zoom=3.2f;yaw=126;tilt=10;
            if(!testSession)FacilityStore.Recover(Slot);
            bool saved=!testSession && File.Exists(Slot);
            data=saved ? FacilityStore.ReadIsland(Slot) : new Island{islandId=Guid.NewGuid().ToString("N")};
            var facilityData=saved ? FacilityStore.Load(Slot,data) : new FacilityStore{islandId=data.islandId};
            if(creative)
            {
                data.creative=true;
                data.opening=OpeningQuest.ForCreativeMode();
                data.familyRead=data.firstCheckIn=true;
            }
            words=JsonUtility.FromJson<Words>(copy.text);
            words.desk.islandName=shoreName;
            var catalog=Resources.Load<FacilityCatalog>("PearlFacilities/Catalog");
            designs=catalog.Extend(designs);
            designs[(int)Kind.Lobby].label="接待中心";
            designs[(int)Kind.Room].label="水上别墅";
            designs[(int)Kind.Pier].label="接驳码头";
            designs[(int)Kind.Lobby].width=5;
            designs[(int)Kind.Lobby].depth=6;
            designs[(int)Kind.Home].depth=designs[(int)Kind.Room].depth=3;
            planting=new GardenStock(this);
            data.facilities=new Facilities(data,facilityData,point=>ShoreWorldFeature.WalkingSurface(point).y,services);
            data.facilities.paths.Blocked+=b=>ShoreUIFeature.Toast(b.name+"   ·   "+desk.Destination(b,data.facilities.paths.Failure(b))+"   ·   "+words.desk.blockedRoute);
            // The arrival island owns its lighting rig.
            simulation = new IslandSimulation(data, () => UnityEngine.Random.Range(0,3));
            simulation.DayChanged += PlayLoopFeature.DayChanged;
            simulation.Dawn += DiveFeature.Sunrise;
            GetComponent<IslandClock>().Initialize(this,simulation);
            GetComponent<LagoonRenderer>().Initialize(data);
            actor=Instantiate(player,transform).transform;
            view=new ResortView(eye,actor);
            playerRig=actor.GetComponentInChildren<Animator>();
            swimAnimator=GetComponent<SwimAnimator>();
            swimAnimator.Initialize(this, actor, playerRig);
            actor.gameObject.SetActive(true);
            bodyTransition=new BodyTransition(playerRig);
            if(playerRig)playerRig.applyRootMotion=false;
            foreach(var t in land.GetComponentsInChildren<Transform>())
                if(t.name=="crescent-palm"||t.name.StartsWith("CoconutPalm")||t.name.StartsWith("palm-"))palms.Add(t.position);
            GetComponent<GuestController>().Initialize(this,data,ShoreWorldFeature.Surface,ShoreWorldFeature.Boat,PlayLoopFeature.GuestChanged);
            floatBob=ShoreWorldFeature.Shape(null,Vector3.zero,Vector3.one*.35f,"FF602E",PrimitiveType.Sphere);
            floatBob.transform.SetParent(transform);floatBob.SetActive(false);
            ShoreWorldFeature.BindCrops();
            foreach(var p in data.plots)if(!p.service && !p.model)p.model=ShoreWorldFeature.Make(p);
            GridFeature.RefreshRocks();MeadowFeature.PlantCover();
            if(saved)destination=ShoreWorldFeature.Surface(data.playerPosition);
            else {destination=ShoreWorldFeature.Surface(spawn);ShoreWorldFeature.Scatter();}
            actor.position=destination;
            actor.rotation=Quaternion.Euler(0,yaw,0);
            // The pickup sphere is a trigger. Give the upright avatar its own solid body.
            walker=actor.GetComponent<CharacterController>();
            if(!walker)walker=actor.gameObject.AddComponent<CharacterController>();
            walker.height=1.76f;walker.radius=.28f;walker.center=Vector3.up*.88f;
            walker.skinWidth=.028f;walker.stepOffset=.26f;walker.minMoveDistance=0;
            walker.slopeLimit=48;
            Garden.unlimited=creative;
            OceanJournal.Connect(data,testSession||trialSlot!=null?null:Slot,
                ()=>PickupFeedFeature.ShowGain(Gain.Universal,1,Item.Empty));
            PrepareOutings(landing);
            ShoreUIFeature.ConnectUI();SwimmerFeature.SetupInteractions();
            Kayak=new KayakRide(this);
            brush=GetComponent<BrushAction>();
            brush.Initialize(this,Garden,ui);
            DiveFeature.SetupReefs();
            planting.Sync();
            data.Ideas.Bind(offer=>Outings.Preparation(offer.target)==null && VisitSpot.Exists(offer.target,land.parent));
            initialized=true;
            Save();
            PlayLoopFeature.CameraPose(true);
            FindNearby();
            Refresh();
            if(!testSession && !data.familyRead && data.opening.Status==OpeningQuest.Stage.Offered &&
                StartingBeach)FirstLandingFeature.FamilyCall();
        }
        internal void Save()
        {
            if(!initialized||data==null||!actor||OnOuting)return;
            if(data.hotbar!=null&&data.reef!=null)
            {
                var before=held;
                Belt.Sync(BackpackFeature.Quantity);
                if(before!=held&&isActiveAndEnabled)ReefUIFeature.RefreshHand();
            }
            if(testSession)return;
            data.playerPosition=Paddling?Kayak.Entry:UsingFacility?seatEntry:diving?lastShore:actor.position;
            Directory.CreateDirectory(Path.GetDirectoryName(Slot));
            data.facilities.store.Save(Slot,data);
        }
        void OnApplicationQuit()=>Save();
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnEnable()
        {
            if(!initialized)return;
            SyncPointer();
        }
        void OnDisable()
        {
            Kayak?.Recall();
            Outings?.Cancel();
            if(UsingFacility)SeatInteractionFeature.StandUp();
            bodyTransition?.Clear();
            shoreContact.Release();
            if(brush)brush.EndScrub();
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            if(actor && Application.isPlaying) Save();
        }
        void OnDestroy()
        {
            Outings?.Dispose();

            if(diving)DiveFeature.RestoreSea();
            if(paints!=null)foreach(var mat in paints.Values)Destroy(mat);
            if(cover)Destroy(cover);
            initialized=false;
        }
        internal ResortView view;
        internal float jumpHeight,verticalSpeed;
        internal CharacterController walker;
        internal readonly PearlTide.Presentation.DeckMotion Deck=new();
        internal void ChangeView()=>view.Toggle();
        internal bool pointerMode;
        internal bool Looking => !modal && !pointerMode;
        internal void SyncPointer()
        {
            bool capture=Looking && !PearlTide.Presentation.IslandPointer.Mobile;
            var mode=capture?CursorLockMode.Locked:CursorLockMode.None;
            if(Cursor.lockState!=mode)Cursor.lockState=mode;
            Cursor.visible=!capture;
        }
        internal void ShoreControls(in PlayerInputFrame input, float dt)
        {
            if(Looking&&Application.isFocused)
            {
                yaw+=input.Look.x*ResortView.Sensitivity;
                tilt=Mathf.Clamp(tilt-input.Look.y*ResortView.Sensitivity,view.FirstPerson?-85:-48,82);
            }
            var motion=Quaternion.Euler(0,yaw,0)*input.Movement;
            if(input.HasPointer)
            {
                var screen=input.Pointer;
                var pointer=RuntimePanelUtils.ScreenToPanel(ui.panel,new Vector2(screen.x,Screen.height-screen.y));
                var pick=ui.panel.Pick(pointer);
                bool over=(pick!=null && pick!=ui && pick!=ui.parent && pick!=ui.panel.visualTree);
                bool aim=!over&&beach.Raycast(eye.ScreenPointToRay(screen),out _,200);
                    if(!view.FirstPerson&&(Looking?input.ControlHeld:!over&&(!ChoosingInteraction||input.ControlHeld)))
                        zoom=Mathf.Clamp(zoom*Mathf.Exp(-input.Scroll/120*.12f),1.65f,16);
                    if(Looking && input.Primary&&!HandPlanting)PlayLoopFeature.Interact();
                    else if(!Looking&&aim&&input.Primary&&!HandPlanting&&beach.Raycast(eye.ScreenPointToRay(screen),out var hit,200))
                        {route?.Clear();destination=hit.point;}
            }
            PlayLoopFeature.Walk(input.Sprint,input.Jump,motion,dt);
            var paths=data.facilities.paths;
            if(paths.recording!=null)
            {
                int result=paths.Sample(actor.position);
                if(result!=0)
                {
                    ShoreUIFeature.Toast(result>0?words.desk.recorded:words.desk.failedRoute);
                    if(result>0)Save();
                }
                if(diving)paths.Cancel();
            }
            if(diving)return;
            PlayLoopFeature.CameraPose();
            PlayLoopFeature.TickFishing(dt);
            FindNearby();
            if(!Leading && HandPlanting && input.Primary && Looking){PlantHeld();return;}
        }
        internal void FindNearby()
        {
            nearby=null;
            float nearest=float.MaxValue;
            foreach(var p in data.plots)
            {
                if(!p.Plant&&p.kind!=Kind.Lobby)continue;
                var d=Distance(actor.position,p.position);
                if(d>=IslandGuideFeature.Reach(p))continue;
                if(p.Plant && (p.Mature||held!=Item.Can||p.Watered(data.weather==2)))continue;
                if(held==Item.Can&&(!p.Plant||p.Mature))continue;
                if(d>nearest)continue;
                nearest=d;nearby=p;
            }
        }
        internal bool CancelGuide()
        {
            if(data.facilities.paths.recording==null)return false;
            data.facilities.paths.Cancel();route?.Clear();destination=actor.position;
            return true;
        }
        internal void GuestServiceNotice(Booking b)
        {
            string message=b.name+"   ·   "+(b.phase==Stay.Empty?words.desk.departed:words.desk.helpDesk);
            ShoreUIFeature.Toast(message);
        }
        internal float zoom=3.2f,yaw=126,tilt=10;
        internal GardenStock planting;
        int IGardenStock.Capacity(int stock)=>planting?.Capacity((Item)stock)??0;
        bool IGardenStock.Suitable(int stock,ref Vector3 point)=>planting!=null && planting.Suitable((Item)stock,ref point);
        internal void PlantHeld()
        {
            var item=held;
            if(Leading || modal || submit==null)return;
            BackpackFeature.SelectItem(Belt.active);
            OpenBlueprint("garden-"+(int)item);
        }
        internal bool HandPlanting=>!Leading&&!diving&&(held==Item.Seed||held==Item.Coconut);
        internal Texture2D cover;
        internal const int W=512,H=296;
        internal Dictionary<string,Material> paints=new();
        internal List<Vector3> palms=new();
        internal GameObject floatBob;
        internal Vector3 spawn=new(-158,0,-29);
        internal Transform actor;
        internal Animator playerRig;
        internal readonly RaycastHit[] steps=new RaycastHit[16];
        internal static float Distance(Vector3 a, Vector3 b)
        {
            a.y=b.y=0;
            return Vector3.Distance(a,b);
        }
        internal static void Animate(Animator rig,float speed)
        {
            if(!rig || !rig.isActiveAndEnabled)return;
            bool moving=speed>.08f;
            var current=rig.IsInTransition(0)?rig.GetNextAnimatorStateInfo(0):rig.GetCurrentAnimatorStateInfo(0);
            if(!moving && (current.IsName("pickup")||current.IsName("water")))return;
            bool running=speed>3.25f;
            string state=!moving?"idleClip":running?"runClip":"walkClip";
            // Unit-scale planted-foot speeds of HumanF Walk01 and Run01.
            rig.speed=moving?Mathf.Clamp(speed/((running?4.06f:2.28f)*rig.humanScale),.68f,1.4f):1;
            if(!current.IsName(state))rig.CrossFadeInFixedTime(state,.15f);
        }
    }
}
