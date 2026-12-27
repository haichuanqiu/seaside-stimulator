using System;
using System.Collections.Generic;
using PearlTide.Presentation;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ShoreUIController
    {
        readonly IslandPlay _owner;
        internal ShoreUIController(IslandPlay _owner) => this._owner = _owner;

        internal void Label(string key,string caption)
        {
            var label=_owner.ui.Q<TextElement>(key);
            if(label.text!=caption)label.text=caption;
        }
        internal void Show(string key,bool visible)=>_owner.ui.Q(key).style.display=visible?DisplayStyle.Flex:DisplayStyle.None;
        internal void Bind(string key,Action action)=>_owner.ui.Q<Button>(key).clicked+=()=>{if(_owner.Ready&&!_owner.Scrubbing && !_owner.OnOuting && (!_owner.Leading || key is "close" or "confirm" or "dismiss"))action();};
        internal void Toast(string caption)
        {
            Label("notice",caption);
            _owner.noticeUntil=Time.unscaledTime+2.6f;
        }
        void Tool(string key,Texture2D image)
        {
            var pic=_owner.ui.Q(key).Q(className:"toolArt");
            if(image)pic.style.backgroundImage=image;
            else pic.generateVisualContent+=ctx=>DrawItem(ctx,key);
        }
        internal void DrawItem(MeshGenerationContext context,string key)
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
                case "messages":
                    Line(ink,2,3,5,32,5,32,23,16,23,9,29,9,23,3,23,3,5);
                    for(int x=10;x<=24;x+=7)Line(aqua,3,x,14,x+1,14);
                    break;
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
        VisualElement interactionList;
        Label wheelHint;
        bool previousTouch;
        internal void BindInteractions()
        {
            interactionList=_owner.ui.Q("interactions");
            wheelHint=_owner.ui.Q<Label>("interactionWheel");
            wheelHint.RegisterCallback<ClickEvent>(_=>{
                if(PearlTide.Presentation.IslandPointer.Mobile && _owner.CanInteract && _owner.interactions.Count>_owner.interactionRows.Length)
                    _owner.interactions.Scroll(-1);
            });
            for(int i=0;i<_owner.interactionRows.Length;i++)_owner.interactionRows[i]=new IslandPlay.InteractionRow(_owner,i);
        }
        internal void DrawInteractions()
        {
            int count=_owner.interactions.Count,index=_owner.interactions.Index;
            bool touch=PearlTide.Presentation.IslandPointer.Mobile;
            if(_owner.previousCount!=count||_owner.previousIndex!=index||previousTouch!=touch)
            {
                previousTouch=touch;
                interactionList.style.display=count>0?DisplayStyle.Flex:DisplayStyle.None;
                wheelHint.pickingMode=touch?PickingMode.Position:PickingMode.Ignore;
                wheelHint.style.display=count>(touch?_owner.interactionRows.Length:1)?DisplayStyle.Flex:DisplayStyle.None;
                if(count>1)wheelHint.text=touch ? $"更多  {index+1} / {count}" : string.Format(_owner.words.wheel,index+1,count);
                _owner.previousCount=count;
                _owner.previousIndex=index;
            }
            int first=Mathf.Clamp(index-1,0,Mathf.Max(0,count-_owner.interactionRows.Length));
            for(int i=0;i<_owner.interactionRows.Length;i++)
            {
                int row=first+i;
                _owner.interactionRows[i].Show(_owner,row<count?_owner.interactions[row]:default,row==index&&row<count);
            }
        }
        internal void ConnectUI()
        {

            _owner.ui=_owner.GetComponent<UIDocument>().rootVisualElement;
            _owner.ui.pickingMode=PickingMode.Ignore;
            _owner.GetComponent<IslandHud>().Initialize(_owner,_owner.data,_owner.ui);

            Bind("menu",_owner.TogglePointer);
            _owner.IslandHudFeature.BindTouchHud();
            Bind("ferryMap",()=>_owner.Navigate?.Invoke("map"));
            Bind("snapBook",()=>_owner.Navigate?.Invoke("camera"));
            Bind("visitSite",()=>_owner.Navigate?.Invoke("site"));

            _owner.PickupFeedFeature.BindFeed();
            var font=PearlTide.Presentation.IslandUIFont.Display;
            _owner.ui.style.unityFontDefinition=FontDefinition.FromFont(font);
            _owner.ui.style.unityFont=font;
            _owner.ui.Q("coin").style.backgroundImage=_owner.icons[3];
            _owner.ui.Q("sun").style.backgroundImage=_owner.icons[4];
            _owner.ReefUIFeature.SetupTools();
            Tool("build",_owner.icons[0]);
            Tool("journal",_owner.icons[1]);
            Tool("hotel",_owner.icons[2]);
            Tool("messages",null);
            Tool("tasks",null);
            Tool("island",null);
            _owner.desk=new IslandDesk(_owner, _owner.ui,_owner.data,_owner.words.desk,_owner.words.reef,_owner.designs,_owner.coralIcons,Panel,_owner.PlayLoopFeature.Accept,
                _owner.Save,kind=>{_owner.Close();_owner.OpenBuildCatalog(kind);},b=>{
                    if(_owner.data.facilities.paths.Begin(b)){_owner.Close();_owner.FootpathFeature.WalkTo(b.position,.85f);}
                });
            Bind("next",()=>{_owner.Close();_owner.pointerMode=false;_owner.FollowGuide();_owner.SyncPointer();});
            Bind("dismiss",_owner.Close);
            Bind("journal",()=>Panel(5));Bind("hotel",()=>Panel(1));
            void Chat(bool notification)
            {
                if(_owner.Paddling || _owner.modal)return;
                BeginModal();
                _owner.desk.OpenInbox(notification);
            }
            Bind("messages",()=>Chat(false));
            Bind("chatPing",()=>Chat(true));
            Bind("ideas",()=>Panel(7));Bind("tasks",()=>Panel(3));Bind("island",()=>Panel(0));
            Bind("act",()=>{if(_owner.CanLaunch)_owner.Kayak.Launch();else if(_owner.diving)_owner.DiveFeature.DiveAction();else _owner.PlayLoopFeature.Interact();});
            Bind("build",()=>{_owner.renovate?.Invoke();});
            Bind("close",_owner.Close);Bind("confirm",()=>_owner.confirm?.Invoke());
        }
        void Entry(Texture2D icon,string text,string value="")
        {
            var row=new VisualElement();row.AddToClassList("row");row.AddToClassList("entry");
            if(icon){
                var pic=new VisualElement();pic.AddToClassList("picture");pic.style.backgroundImage=icon;
                if(System.Array.IndexOf(_owner.icons,icon)>=0)pic.style.unityBackgroundImageTintColor=new Color(.18f,.42f,.4f);
                row.Add(pic);
            }
            row.Add(new Label(text));
            if(value!=""){var v=new Label(value);v.AddToClassList("value");row.Add(v);}
            _owner.ui.Q("content").Add(row);
        }
        internal void Offer(string caption,Action action)
        {
            Show("confirm",true);Label("confirm",caption);_owner.confirm=action;
        }
        internal void Talk(Booking guest)
        {
            var w=_owner.words.dialogue;
            var task=_owner.words.desk;
            var world=_owner.data.facilities;
            BeginModal();
            _owner.ui.Q("shade").AddToClassList("talking");
            Show("shade",true);
            Show("content",false);
            Show("nursery",false);
            Show("speech",true);
            Label("heading",guest.name);
            string speech;
            string reply=_owner.words.bye;
            Action answer=_owner.Close;
            if(_owner.data.Follower==guest)
            {
                speech="我跟着你走。要在这里等你吗？";
                reply="再等等";
                answer=()=>{
                    _owner.GetComponent<GuestController>().StayFor(guest)?.PauseWish();
                    _owner.Close();_owner.Save();
                };
            }
            else if(world.paths.Failed(guest))
            {
                speech=string.Format(w.lost,_owner.desk.Destination(guest,world.paths.Failure(guest)));
                reply=task.seeTask;
                answer=()=>{_owner.Close();Panel(3);};
            }
            else if(guest.waiting)
            {
                speech=w.waiting;
                reply=task.fix;
                answer=()=>{_owner.Close();Panel(2);};
            }
            else if (guest.phase == Stay.InRoom && guest.visit == "ordinary")
                speech = "这几天我想自己走走，听听海浪。";
            else if(guest.phase==Stay.InRoom)
            {
                var offer = SeasonCatalog.Current.Find(guest.visit);
                if(guest.request)_owner.data.Ideas.Refresh();
                if(!guest.request)
                {
                    speech=offer?.message;
                reply="我来想办法";
                answer=()=>
                {
                    if(!_owner.desk.AcceptWish(guest))return;
                    Label("heading","我");
                    Label("speech","我想到啦！"+offer.thought+"\n「"+offer.title+"」已记入灵感册。");
                    Offer("打开灵感册",()=>{_owner.Close();Panel(7);});
                };
            }
            else if(offer?.Construction!=null && !_owner.data.Ideas.Ready(offer.id))
            {
                speech="等你准备好了，再带我去看看吧。";
                reply="查看灵感";
                answer=()=>{_owner.Close();_owner.desk.OpenIdea(guest.visit);};
            }
            else if(_owner.Outings.Preparation(offer?.target) is string missing)
                {
                    bool sailing=System.Array.IndexOf(FishingWaters.Shows,offer?.target)>=0;
                    speech=missing;
                    reply=sailing?"规划航线":"打开主页";
                    answer=()=>{_owner.Close();Panel(0);_owner.desk.OpenSeasonTab(sailing?1:3);};
                }
                else if(offer!=null && !_owner.data.Ideas.Ready(offer.id))
                {
                    speech="得先有一座接驳码头，我们才好出发。";
                }
                else
                {
                    speech="现在带我过去吗？";
                    reply=offer?.Construction!=null?"做好了，跟我来":"跟我来";
                    answer=()=>{
                        if(_owner.GetComponent<GuestController>().StayFor(guest)?.Lead()!=true){_owner.Close();return;}
                        _owner.pointerMode=false;
                        if(_owner.fishing>0){_owner.fishing=0;_owner.floatBob.SetActive(false);}
                        _owner.nearby=null;
                        _owner.Close();_owner.Save();
                        Toast("带客人到目标旁选择「邀请」，或和客人说「再等等」");
                    };
                }
            }
            else speech=guest.phase switch{
                Stay.Arriving=>w.arriving,
                Stay.Finished=>SeasonCatalog.Current.Find(guest.visit)?.thanksChat??"谢谢你带我去体验！",_=>w.leaving};
            Label("speech",speech);
            Offer(reply,answer);
        }
        internal void Sleep(Plot bedside=null)
        {
            if(bedside==null && _owner.data.Find(Kind.Home)==null){Toast(_owner.words.home);return;}
            Panel(4);
        }
        internal void SellCatch()
        {
            int value=ResortPayments.SellCatch(_owner.data);
            if(value<=0)return;
            _owner.PlayLoopFeature.Receive(IslandPlay.Gain.Money,value);
            _owner.RollEcho();_owner.Save();_owner.Close();
        }

        internal void BeginModal()
        {
            _owner.route?.Clear();_owner.modal=true;
            _owner.SyncPointer();
            Show("act",false);Show("notice",false);
            _owner.destination=_owner.actor.position;
        }
        internal void Panel(int page)
        {
            if(_owner.Leading||_owner.Scrubbing)return;
            BeginModal();
            if(page!=4)
            {
                if(page==3&&!_owner.diving)
                {
                    _owner.Guide();
                    if(_owner.next==IslandPlay.Step.Wish)Show("next",false);
                    Show("marker",false);
                }
                _owner.desk.Open(page,_owner.diving);
                return;
            }
            Show("shade",true);Show("confirm",false);
            Label("heading",_owner.words.sleepTitle);
            _owner.ui.Q("content").Clear();
            Entry(_owner.designs[0].icon,string.Format(_owner.words.dayLabel,_owner.data.day)+"    "+_owner.Weather,string.Format(_owner.words.dayLabel,_owner.data.day+1));
            Offer(_owner.words.sleep,()=>{_owner.Close();_owner.simulation.Sleep();});
        }
    }
}
