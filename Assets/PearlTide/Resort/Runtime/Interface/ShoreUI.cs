using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    public partial class IslandPlay
    {
        [Serializable] class GuestLines
        {
            public string arriving,preparing,ready,invited,eating,finished,leaving,lost,waiting;
        }
        [Serializable] class Words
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
        Words words;

        IslandDesk desk;
        VisualElement ui;
        Action confirm;
        Button[] cards=new Button[8];
        internal string Weather=>data.weather switch{0=>"晴",1=>"多云",_=>"雨"};
        void Label(string key,string caption)
        {
            var label=ui.Q<TextElement>(key);
            if(label.text!=caption)label.text=caption;
        }
        void Show(string key,bool visible)=>ui.Q(key).style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
        void Bind(string key,Action action)=>ui.Q<Button>(key).clicked+=()=>{if(Ready&&!Scrubbing && (!Leading || key is "close" or "confirm" or "dismiss"))action();};
        void Toast(string caption)
        {
            Label("notice",caption);
            noticeUntil=Time.unscaledTime+2.6f;
        }
        void Tool(string key,Texture2D image)
        {
            var pic=ui.Q(key).Q(className:"toolArt");
            if(image)pic.style.backgroundImage=image;
            else pic.generateVisualContent+=ctx=>DrawItem(ctx,key);
        }
        static void DrawFish(MeshGenerationContext context)
        {
            var p=context.painter2D;
            p.fillColor=new Color(.12f,.45f,.46f);
            p.BeginPath();p.MoveTo(new Vector2(2,8));p.LineTo(new Vector2(9,13));
            p.BezierCurveTo(new Vector2(17,3),new Vector2(29,5),new Vector2(35,14));
            p.BezierCurveTo(new Vector2(28,24),new Vector2(17,25),new Vector2(9,16));
            p.LineTo(new Vector2(2,22));p.ClosePath();p.Fill();
            p.fillColor=Color.white;p.BeginPath();p.Arc(new Vector2(27,13),2,0,360);p.Fill();
        }
        void DrawItem(MeshGenerationContext context,string key)
        {
            var pen=context.painter2D;
            var ink=new Color32(37,82,75,255);
            var wood=new Color32(183,104,48,255);
            var aqua=new Color32(58,153,147,255);
            void Line(Color color,float width,params int[] xy)
            {
                pen.strokeColor=color;pen.lineWidth=width;pen.lineCap=LineCap.Round;
                pen.BeginPath();pen.MoveTo(new Vector2(xy[0],xy[1]));
                for(int i=2;i<xy.Length;i+=2)pen.LineTo(new Vector2(xy[i],xy[i+1]));
                pen.Stroke();
            }
            switch(key)
            {
                case "tasks":
                    Line(ink,2,8,5,29,5,29,28,8,28,8,5);
                    Line(wood,3,14,4,23,4);
                    Line(aqua,3,12,14,16,18,24,10);
                    Line(ink,2,13,23,24,23);break;
                case "island":
                    Line(ink,3,3,25,10,22,19,21,26,22,33,25);
                    Line(wood,3,19,21,18,13,15,8);
                    Line(aqua,3,4,13,9,8,15,8,22,6,29,10);
                    Line(ink,2,7,4,15,8,22,15);break;
                case "hand":
                    Line(ink,3,12,26,5,15,6,13,12,16,10,6,13,5,16,13,16,3,19,3,20,13,22,5,25,6,24,14,28,9,30,11,27,22,23,26,12,26);break;
                case "brush":
                    Line(wood,5,7,26,21,12);
                    Line(ink,3,15,10,24,19,31,11,22,3,15,10);
                    Line(aqua,5,20,9,25,14);break;
                case "rod":
                    Line(ink,1.7f,6,26,18,7,28,3,28,21);
                    Line(wood,4,6,26,13,15);Line(aqua,5,28,18,28,21);break;
                case "water":
                    Line(ink,2,13,13,13,6,22,6,22,13,29,11,31,16,24,22);
                    Line(aqua,4,15,22,5,11);Line(ink,3,3,12,7,9);
                    Line(aqua,12,14,19,22,19);Line(ink,2,9,25,27,25);break;
                case "fish":
                    Line(ink,3,5,25,5,14,30,14,30,25,30,14,25,6,10,6,5,14);
                    Line(aqua,2,9,10,27,10);Line(aqua,2,16,6,14,14);Line(aqua,2,21,6,23,14);break;
                case "can":
                    Line(ink,3,4,22,8,12,17,6,26,9,32,21,24,25,9,25,4,22);
                    Line(wood,6,11,19,17,12,23,14,25,19,15,20);break;
                default:
                    Line(ink,3,9,26,22,9,21,4);Line(aqua,3,25,26,13,9,14,4);break;
            }
        }
        sealed class InteractionRow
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
                        game.ActivateNearby(bound);
                    pressedTarget=null;
                });
                icon=root.Q(className:"toolArt");
                root.style.display=DisplayStyle.None;
                icon.generateVisualContent+=ctx=>{
                    if(bound is Collectible item && item)
                    {
                        if(item.shell!=null&&item.shell.conch>0)DrawConch(ctx);
                        else game.DrawStack(ctx,item.Kind);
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
                game.SetStackImage(icon,Item.Empty);
                if(game.Leading && option.plot!=null)
                {
                    label.text="邀请";
                    icon.style.backgroundImage=game.designs[(int)option.plot.kind].icon;
                }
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
                    label.text=conch?game.words.gains[(int)Gain.Conch]:game.ItemName(item.Kind);
                    game.SetStackImage(icon,item.Kind);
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
        readonly InteractionRow[] interactionRows=new InteractionRow[4];
        VisualElement interactionList;
        Label wheelHint;
        bool previousTouch;
        int previousCount=-1,previousIndex=-1;
        void BindInteractions()
        {
            interactionList=ui.Q("interactions");
            wheelHint=ui.Q<Label>("interactionWheel");
            wheelHint.RegisterCallback<ClickEvent>(_=>{
                if(PearlTide.Presentation.IslandPointer.Mobile && CanInteract && interactions.Count>interactionRows.Length)
                    interactions.Scroll(-1);
            });
            for(int i=0;i<interactionRows.Length;i++)interactionRows[i]=new InteractionRow(this,i);
        }
        void DrawInteractions()
        {
            int count=interactions.Count,index=interactions.Index;
            bool touch=PearlTide.Presentation.IslandPointer.Mobile;
            if(previousCount!=count||previousIndex!=index||previousTouch!=touch)
            {
                previousTouch=touch;
                interactionList.style.display=count>0?DisplayStyle.Flex:DisplayStyle.None;
                wheelHint.pickingMode=touch?PickingMode.Position:PickingMode.Ignore;
                wheelHint.style.display=count>(touch?interactionRows.Length:1)?DisplayStyle.Flex:DisplayStyle.None;
                if(count>1)wheelHint.text=touch ? $"更多  {index+1} / {count}" : string.Format(words.wheel,index+1,count);
                previousCount=count;
                previousIndex=index;
            }
            int first=Mathf.Clamp(index-1,0,Mathf.Max(0,count-interactionRows.Length));
            for(int i=0;i<interactionRows.Length;i++)
            {
                int row=first+i;
                interactionRows[i].Show(this,row<count?interactions[row]:default,row==index&&row<count);
            }
        }
        void ConnectUI()
        {

            ui=GetComponent<UIDocument>().rootVisualElement;
            ui.pickingMode=PickingMode.Ignore;
            GetComponent<IslandHud>().Initialize(this,data,ui);


            Bind("menu",TogglePointer);
            BindTouchHud();
            Bind("ferryMap",()=>Navigate?.Invoke("map"));
            Bind("snapBook",()=>Navigate?.Invoke("camera"));
            Bind("visitSite",()=>Navigate?.Invoke("site"));

            BindFeed();
            var font=PearlTide.Presentation.IslandUIFont.Display;
            ui.style.unityFontDefinition=FontDefinition.FromFont(font);
            ui.style.unityFont=font;
            ui.Q("coin").style.backgroundImage=icons[3];
            ui.Q("sun").style.backgroundImage=icons[4];
            SetupTools();
            Tool("build",icons[0]);
            Tool("journal",icons[1]);
            Tool("hotel",icons[2]);
            Tool("tasks",null);
            Tool("island",null);
            desk=new IslandDesk(ui,data,words.desk,words.reef,designs,coralIcons,Panel,Accept,
                Save,kind=>{Close();RequestPreset(kind);},b=>{
                    if(data.facilities.paths.Begin(b)){Close();WalkTo(b.position,.85f);}
                },()=>Receive(Gain.Money,1200));
            Bind("next",()=>{Close();pointerMode=false;FollowGuide();SyncPointer();});
            Bind("dismiss",Close);
            Bind("journal",()=>Panel(5));Bind("hotel",()=>Panel(1));
            Bind("tasks",()=>Panel(3));Bind("island",()=>Panel(0));
            Bind("act",()=>{if(diving)DiveAction();else Interact();});
            Bind("build",()=>{if(diving)OpenCatalog(true);else renovate();});
            Bind("amenities",()=>OpenCatalog(diving||new PlacementChoice(held).Marine));
            Bind("landTab",()=>OpenCatalog(false));
            Bind("seaTab",()=>OpenCatalog(true));
            Bind("prevBuild",()=>ChangePage(-1));
            Bind("nextBuild",()=>ChangePage(1));
            Label("landTab",words.landTab);Label("seaTab",words.seaTab);
            Bind("end",EndBuild);Bind("rotate",RotateBuild);
            Bind("snapBuild",ToggleSnap);
            Bind("moveBuild",()=>{
                CancelMove();relocating=true;erase=false;HidePlacement();RefreshStrip();
            });
            Bind("remove",()=>{
                if(placement.Moving is Plot target)
                {
                    CancelMove();
                    Dismantle(target,true);
                    return;
                }
                erase=!erase;relocating=!erase;HidePlacement();RefreshStrip();
            });
            Bind("close",Close);Bind("confirm",()=>confirm?.Invoke());
            for(int i=0;i<cards.Length;i++)
            {
                int index=i;
                var card=cards[i]=ui.Q<Button>("design"+i);
                card.clicked+=()=>ToggleBuildChoice(visibleDesigns[index]);
                card.Q(className:"picture").generateVisualContent+=ctx=>DrawStack(ctx,visibleDesigns[index].item);
            }
            Label("hint","");
        }
        internal void PresentNavigation()
        {
            bool open=MenuVisible;
            UpdateTouchHud();
            Show("plantPoint",!Leading&&HandPlanting&&!modal&&!open);
            if(!Leading&&HandPlanting&&!modal&&!open)
            {
                var plan=placement.Evaluate(new PlacementChoice(held),HandHit(),0,PlacementPlayer);
                var p=plan.plot;
                var point=eye.WorldToViewportPoint(p.position+Vector3.up*.04f);
                var mark=ui.Q("plantPoint");
                mark.style.left=Length.Percent(point.x*100);
                mark.style.top=Length.Percent((1-point.y)*100);
                mark.EnableInClassList("invalid",!plan.Valid);
            }
            var screen=ui.Q("screen");
            bool mobileHud=PearlTide.Presentation.IslandPointer.Mobile;
            screen.EnableInClassList("touchHud",mobileHud);
            screen.EnableInClassList("expanded",open);
            screen.EnableInClassList("constructing",building);
            screen.EnableInClassList("covered",modal);
            Show("deskFrame",open||desk.Visible);
            Show("ferryMap",open&&!diving);
            Show("snapBook",open&&!diving);
            Show("visitSite",open&&!diving);
            Show("build",!Leading&&!building&&!Scrubbing&&!modal);
            Show("amenities",!Leading&&!building&&!Scrubbing&&!modal);
            Label("buildLabel",diving?"海底布置":PearlTide.Presentation.IslandPointer.Mobile?"建造":"建造  B");
            bool track=!modal&&!open&&!building&&!Scrubbing;
            if(track && data.Level<2 && ((TouchMode && !diving) || data.shellErrand || data.opening.Completed ||
                data.opening.Status==OpeningQuest.Stage.Offered))OpeningHint(false);
            else desk.PresentTracking(track);
            Show("hint",building&&!string.IsNullOrEmpty(ui.Q<Label>("hint").text));
            Show("depth",submerged&&!building);
            Show("menu",!Leading&&!building&&!Scrubbing);
            Show("tools",!Leading&&!building);
            bool budgetVisible=building||PlacingUnderwater&&carrying==null;
            Show("budget",budgetVisible);
            Label("menu",open?words.collapse:PearlTide.Presentation.IslandPointer.Mobile?"菜单":words.menu);
            if(submerged)Label("depth",(-diver.y).ToString("0.0")+" m");
            if(budgetVisible)Label("budget",string.Format(words.budget,data.money.ToString("N0")));
            Label("guideSection",words.goalHeading);
        }
        readonly PlacementChoice[] visibleDesigns=new PlacementChoice[8];
        readonly System.Collections.Generic.List<PlacementChoice> catalog=new();
        int buildPage;
        void OpenCatalog(bool marine)
        {
            buildPage=0;
            var hand=new PlacementChoice(held);
            if(marine)
            {
                SelectBuild(hand.Marine?hand:new PlacementChoice(Item.Rack));
                return;
            }
            BeginBuild(Kind.Flower);
            ToggleBuildChoice(choice);
        }
        void ChangePage(int delta)
        {
            int next=buildPage+delta;
            if(next<0||next*cards.Length>=catalog.Count)return;
            buildPage=next;
            var first=catalog[next*cards.Length];
            if(!first.Marine && NativeStructure(first.kind))first=new PlacementChoice(Kind.Flower);
            SelectBuild(first);
            ToggleBuildChoice(choice);
        }
        string ShortColors(Item key)
        {
            string text="";
            for(int i=0;i<4;i++)if((ReefStack.Colors(key)&(1<<i))!=0)text+=reefText.colors[i][0];
            return text;
        }
        void RefreshStrip()
        {
            bool sea=choice.Marine;
            catalog.Clear();
            if(sea)
            {
                catalog.Add(new PlacementChoice(Item.Rack));
                catalog.Add(new PlacementChoice(Item.Rock));
                var stacks=new System.Collections.Generic.SortedSet<Item>();
                foreach(var r in Garden.stored)stacks.Add(ReefStack.Key(r));
                foreach(var key in stacks)catalog.Add(new PlacementChoice(key));
            }
            else
            {
                for(Kind k=Kind.Home;k<=Kind.Cushion;k++)
                    if(k!=Kind.Shell&&k!=Kind.Dinner)catalog.Add(new PlacementChoice(k));
                catalog.Insert(2,new PlacementChoice(Kind.Boardwalk));
                if(data.facilities.Pending!=null)catalog.Add(new PlacementChoice(Kind.Dinner));
            }
            int pages=(catalog.Count+cards.Length-1)/cards.Length;
            int current=catalog.FindIndex(x=>x.item==choice.item&&x.kind==choice.kind);
            buildPage=current>=0?current/cards.Length:Mathf.Min(buildPage,pages-1);
            Show("buildPages",pages>1);
            Label("buildIndex",$"{buildPage+1} / {pages}");
            ui.Q("prevBuild").SetEnabled(buildPage>0);
            ui.Q("nextBuild").SetEnabled(buildPage+1<pages);
            ui.Q("landTab").EnableInClassList("active",!sea);
            ui.Q("seaTab").EnableInClassList("active",sea);
            Show("remove",!sea);
            Show("moveBuild",!sea);
            Label("moveBuild",words.desk.move);
            Label("snapBuild",placement.SnapEnabled?words.desk.snap:words.desk.free);
            ui.Q("moveBuild").EnableInClassList("active",relocating||placement.Moving!=null);
            ui.Q("snapBuild").EnableInClassList("active",placement.SnapEnabled);
            ui.Q("remove").EnableInClassList("active",erase);
            ui.Q("rotate").SetEnabled(HasBuildChoice);
            for(int i=0;i<cards.Length;i++)
            {
                var card=cards[i];
                int index=i+buildPage*cards.Length;
                card.style.display=index<catalog.Count?DisplayStyle.Flex:DisplayStyle.None;
                if(index>=catalog.Count)continue;
                var entry=visibleDesigns[i]=catalog[index];
                var item=entry.item;
                var pic=card.Q(className:"picture");
                SetStackImage(pic,item);
                if(!sea && NativeStructure(entry.kind) && serviceIcons.TryGetValue(Role(entry.kind),out var icon) && icon)
                    pic.style.backgroundImage=new StyleBackground(icon);
                else if(!sea)pic.style.backgroundImage=designs[(int)entry.kind].icon;
                pic.MarkDirtyRepaint();
                card.EnableInClassList("active",HasBuildChoice&&placement.Moving==null&&index==current);
                card.tooltip=sea?ItemName(item):designs[(int)entry.kind].label;
                card.Q<Label>(className:"designName").text=item>=Item.Reef?reefText.forms[ReefStack.Shape(item)]:card.tooltip;
                int count=Quantity(item);
                int cost=sea?Placement.Price(item):designs[(int)entry.kind].cost;
                card.Q<Label>(className:"price").text=!sea&&NativeStructure(entry.kind)?"建造模式":count>=0?(item>=Item.Reef?ShortColors(item)+"  ":"")+"× "+count:cost.ToString("N0");
            }
        }
        string Status=>data.stay switch{
            Stay.Sailing when data.Current.BeforeBoat(data)=>string.Format(words.desk.arrivalTime,data.Current.arrival),
            Stay.Empty=>words.guest,
            Stay.InRoom=>Leading?"带客人到餐桌旁，选择「邀请」":data.request?"布置晚餐蓝图，找客人说「跟我来」":words.newWish,
            Stay.Relaxing=>words.activeWish,Stay.Finished=>words.endWish,
            _=>words.desk.state[(int)data.stay]};
        internal void Refresh()
        {
            Show("marker",false);
            Show("notice",Time.unscaledTime<noticeUntil);
            var paths=data.facilities.paths;
            if(paths.recording is Demonstration r)
            {
                bool started=r.line.Count>0;
                var target=started?r.to:r.from;
                var v=eye.WorldToViewportPoint(target+Vector3.up*1.2f);
                if(v.z<=0){v.x=1-v.x;v.y=0;}
                var mark=ui.Q("marker");
                mark.style.left=Mathf.Clamp(v.x*ui.contentRect.width-35,14,ui.contentRect.width-85);
                mark.style.top=Mathf.Clamp((1-v.y)*ui.contentRect.height-18,90,ui.contentRect.height-160);
                var place=desk.Destination(paths.teaching,r);
                mark.style.left=Mathf.Clamp(v.x*ui.contentRect.width-85,12,ui.contentRect.width-220);
                Label("marker",(started?place:words.desk.startPoint)+"  "+Mathf.CeilToInt(Distance(actor.position,target))+" m");
                Show("marker",true);
                Label("notice",started?string.Format(words.desk.walkEnd,paths.Remaining,place):string.Format(words.desk.walkStart,place));
                Show("notice",true);
            }
            else if(!modal&&!MenuVisible && !building && data.Level<2 && !diving)MarkBeachGoal();
            if(Leading || TouchMode && (UsingFacility || MenuVisible)) { Show("act",false); return; }
            Show("act",nearby!=null||held==Item.Rod||HandPlanting);
            if(HandPlanting)
            {
                Label("act",words.plantNow+"  "+ItemName(held));
                ui.Q("act").SetEnabled(true);return;
            }
            if(held==Item.Rod){Label("act",fishing>0?words.wait:words.cast);ui.Q("act").SetEnabled(fishing<=0);return;}
            if(nearby==null)return;
            string action=data.facilities.IsFurniture(nearby)?
                data.facilities.Interaction(nearby)==Kind.Dinner?"查看餐桌":
                data.facilities.Interaction(nearby)==Kind.Lobby?words.hotelAction:nearby.kind==Kind.Candle?
                (nearby.wet?words.desk.light:words.desk.snuff):designs[(int)nearby.kind].label:
                nearby.kind==Kind.Lobby?words.hotelAction:words.waterAction;
            ui.Q("act").SetEnabled(true);
            Label("act",(Looking&&!PearlTide.Presentation.IslandPointer.Mobile?"左键    ":"")+action);
        }
        internal void Close(){
            if(familyCall)
            {
                familyCall=false;
                Label("close","关闭");
                ui.Q("shade").RemoveFromClassList("family");
                Show("familyArt",false);
                Save();
            }
            if(bagOpen){CloseBag();return;}modal=false;desk.Hide();Show("shade",false);confirm=null;
            SyncPointer();
            ui.Q("shade").RemoveFromClassList("talking");Show("speech",false);
            ui.Q("sheet").RemoveFromClassList("reefSheet");Show("nursery",false);Show("content",true);
        }
        void Entry(Texture2D icon,string text,string value="")
        {
            var row=new VisualElement();row.AddToClassList("row");row.AddToClassList("entry");
            if(icon){
                var pic=new VisualElement();pic.AddToClassList("picture");pic.style.backgroundImage=icon;
                if(System.Array.IndexOf(icons,icon)>=0)pic.style.unityBackgroundImageTintColor=new Color(.18f,.42f,.4f);
                row.Add(pic);
            }
            row.Add(new Label(text));
            if(value!=""){var v=new Label(value);v.AddToClassList("value");row.Add(v);}
            ui.Q("content").Add(row);
        }
        void Offer(string caption,Action action)
        {
            Show("confirm",true);Label("confirm",caption);confirm=action;
        }
        void Talk(Booking guest)
        {
            var w=words.dialogue;
            var task=words.desk;
            var world=data.facilities;
            BeginModal();
            ui.Q("shade").AddToClassList("talking");
            Show("shade",true);
            Show("content",false);
            Show("nursery",false);
            Show("speech",true);
            Label("heading",guest.name);
            string speech;
            string reply=words.bye;
            Action answer=Close;
            if(data.Follower==guest || guest.phase is Stay.Invited or Stay.Relaxing)
            {
                speech=data.Follower==guest?"我跟着你走。要在这里等你吗？":"要我先停下来，等你准备好吗？";
                reply="再等等";
                answer=()=>{
                    GetComponent<GuestController>().StayFor(guest)?.PauseWish();
                    Close();Save();
                };
            }
            else if(world.paths.Failed(guest))
            {
                speech=string.Format(w.lost,desk.Destination(guest,world.paths.Failure(guest)));
                reply=task.seeTask;
                answer=()=>{Close();Panel(3);};
            }
            else if(guest.waiting)
            {
                speech=w.waiting;
                reply=task.fix;
                answer=()=>{Close();Panel(2);};
            }
            else if(guest.phase==Stay.InRoom)
            {
                if(!guest.request)
                {
                    speech="想在海风里吃顿晚餐。这是我的蓝图，一张桌子、两个座位，再点一盏烛光。准备好后，来带我过去吧。";
                    reply="收下蓝图";
                    answer=()=>{desk.AcceptWish(guest);Close();Toast("收到海风晚餐蓝图 · 在任务中布置");};
                }
                else
                {
                    speech="要带我去吃晚餐了吗？";
                    reply="跟我来";
                    answer=()=>{
                        if(GetComponent<GuestController>().StayFor(guest)?.Lead()!=true){Close();return;}
                        pointerMode=false;
                        if(fishing>0){fishing=0;floatBob.SetActive(false);}
                        nearby=null;
                        Close();Save();
                        Toast("带客人到桌边选择「邀请」，或和客人说「再等等」");
                    };
                }
            }
            else speech=guest.phase switch{
                Stay.Arriving=>w.arriving,
                Stay.Finished=>w.finished,_=>w.leaving};
            Label("speech",speech);
            Offer(reply,answer);
        }
        void Sleep(Plot bedside=null)
        {
            if(bedside==null && data.Find(Kind.Home)==null){Toast(words.home);return;}
            Panel(4);
        }
        void SellCatch()
        {
            if(data.Sale<=0)return;
            Receive(Gain.Money,data.Sale);
            data.money+=data.Sale;
            data.shells=data.fish=0;
            RollEcho();Save();Close();
        }

        void BeginModal()
        {
            route?.Clear();modal=true;
            SyncPointer();
            Show("act",false);Show("notice",false);
            destination=actor.position;
        }
        void Panel(int page)
        {
            if(Leading||building||Scrubbing)return;
            BeginModal();
            if(page!=4)
            {
                if(page==3&&!diving)
                {
                    Guide();
                    if(next==Step.Wish)Show("next",false);
                    Show("marker",false);
                }
                desk.Open(page,diving);
                return;
            }
            Show("shade",true);Show("confirm",false);
            Label("heading",words.sleepTitle);
            ui.Q("content").Clear();
            Entry(designs[0].icon,string.Format(words.dayLabel,data.day)+"    "+Weather,string.Format(words.dayLabel,data.day+1));
            Offer(words.sleep,()=>{Close();simulation.Sleep();});
        }
    }
}
