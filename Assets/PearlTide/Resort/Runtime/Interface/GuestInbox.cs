using System;
using UnityEngine;
using UnityEngine.UIElements;
using Contact=PearlResort.GuestChat.Conversation;

namespace PearlResort
{
    internal sealed class GuestInbox
    {
        readonly Island data;
        readonly DeskWords words;
        readonly ScrollView list,body;
        readonly VisualElement index,content,empty,links,footer,frame,dot;
        readonly Label sender,state,badge;
        readonly Button back,ping,reply;
        readonly Action<VisualElement,string,Action> action;
        readonly Action save;
        readonly Action<int> openIslandTab;
        readonly Action<Booking> locate;
        readonly VisualTreeAsset row=Resources.Load<VisualTreeAsset>("PearlResort/MailRow");
        readonly VisualTreeAsset bubble=Resources.Load<VisualTreeAsset>("PearlResort/ChatLine");
        Contact current;
        Button selected;
        Action returnToPage;
        bool compact,listOnly,showingPing;
        int revision=-1;
        float until;
        internal string NotificationBooking {get;private set;}

        readonly Action hotel;
        readonly Action<string> idea;
    internal GuestInbox(VisualElement root,Island data,DeskWords words,
            Action<VisualElement,string,Action> action,Action save,Action hotel,Action<string> idea,Action<int> openIslandTab,Action<Booking> locate)
        {
            this.hotel=hotel;this.idea=idea;
        this.data=data;
            this.words=words;
            this.action=action;
            this.save=save;
            this.openIslandTab=openIslandTab;
            this.locate=locate;
            frame=root.Q("deskFrame");
            list=root.Q<ScrollView>("mailList");
            body=root.Q<ScrollView>("mailContent");
            index=root.Q("mailIndex");
            content=root.Q("visitMail");
            empty=root.Q("mailEmpty");
            links=root.Q("mailLinks");
            sender=root.Q<Label>("mailFrom");
            state=root.Q<Label>("chatState");
            back=root.Q<Button>("mailBack");
            back.clicked+=()=>returnToPage?.Invoke();
            dot=root.Q("messageDot");
            badge=root.Q<Label>("messageCount");
            ping=root.Q<Button>("chatPing");
            footer=root.Q("chatFooter");
            reply=root.Q<Button>("chatReply");
            reply.clicked+=Send;
            root.Q<Button>("chatSend").clicked+=Send;
            root.Q<Button>("chatHotel").clicked+=hotel;
            root.Q<Button>("chatListBack").clicked+=()=>{listOnly=true;Layout();};
            root.Q("mailPage").RegisterCallback<GeometryChangedEvent>(e=>{
                if(e.newRect.width<=0)return;
                compact=e.newRect.width<745;
                Layout();
            });
            UpdateNotice(false);
        }

        static void Visible(VisualElement e,bool value)=>e.style.display=value?DisplayStyle.Flex:DisplayStyle.None;
        static void Avatar(VisualElement element,string name,bool mine=false)
        {
            var label=element.Q<Label>(className:"chatAvatar");
            label.text=mine?"我":name.Length>1 && (name[0]=='阿'||name.Length>3)?name[^1].ToString():name.Substring(0,1);
            int hash=0;
            foreach(char ch in name)hash=(hash*31+ch)%360;
            label.style.backgroundColor=mine?(Color)new Color32(32,102,91,255):Color.HSVToRGB(hash/360f,.52f,.67f);
        }

        static string Preview(Contact c)=>c.Last.text.Replace('\n',' ');
        static void Count(Label label,int count)
        {
            Visible(label,count>0);
            label.text=count>99?"99+":count.ToString();
        }

        // Called by the existing HUD pass. Only touch UI when a message or
        // read receipt changes, or when the temporary banner expires.
        internal void UpdateNotice(bool inWorld)
        {
            var chat=data.messages;
            if(revision!=chat.revision)
            {
                int total=0;
                foreach(var c in chat.contacts)total+=c.unread;
                Count(badge,total);
                Visible(dot,total!=0);
                var latest=chat.contacts.Count==0?null:chat.contacts[0];
                if(revision>=0 && latest!=null && latest.unread>0)
                {
                    NotificationBooking=latest.booking;
                    Avatar(ping,latest.name);
                    ping.Q<Label>("pingName").text=latest.name;
                    ping.Q<Label>("pingText").text=Preview(latest);
                    until=Time.unscaledTime+5;
                }
                else until=0;
                revision=chat.revision;
            }
            bool show=inWorld && until>Time.unscaledTime;
            if(show==showingPing)return;
            showingPing=show;
            Visible(ping,show);
        }

        void Layout()
        {
            frame.EnableInClassList("compactChat",compact);
            bool populated=data.messages.contacts.Count>0;
            Visible(index,!compact || (populated ? listOnly : returnToPage!=null));
            index.EnableInClassList("emptyIndex",compact && !populated);
            Visible(content,populated && (!compact || !listOnly));
            Visible(empty,!populated);
        }

        internal void Open(string booking,string origin,Action goBack)
        {
            until=0;
            returnToPage=goBack;
            back.text=origin;
            Visible(back,goBack!=null);
            var chat=data.messages;
            var wanted=chat.Find(booking)??chat.contacts.Find(c=>c.unread>0)??current;
            if(wanted==null && chat.contacts.Count>0)wanted=chat.contacts[0];
            list.Clear();
            listOnly=false;
            selected=null;
            foreach(var contact in chat.contacts)
            {
                var card=(Button)row.Instantiate()[0];
                Avatar(card,contact.name);
                card.Q<Label>("sender").text=contact.name;
                card.Q<Label>("sentAt").text=contact.Last.day==data.day?contact.Last.Time:$"第{contact.Last.day}天";
                card.Q<Label>("preview").text=Preview(contact);
                Count(card.Q<Label>("unread"),contact.unread);
                card.clicked+=()=>Read(card,contact);
                list.Add(card);
                if(contact==wanted)selected=card;
            }
            if(selected!=null)
            {
                Read(selected,wanted);
                list.schedule.Execute(()=>{if(selected?.panel!=null)list.ScrollTo(selected);});
            }
            else Layout();
        }

        void Read(Button card,Contact contact)
        {
            selected?.RemoveFromClassList("selected");
            selected=card;
            current=contact;
            listOnly=false;
            Layout();
            selected.AddToClassList("selected");
            if(contact.unread>0)
            {
                data.messages.Read(contact);
                Count(card.Q<Label>("unread"),0);
                save();
            }
            UpdateNotice(false);
            sender.text=contact.name;
            body.Clear();
            GuestChat.Line last=null;
            foreach(var line in contact.lines)
            {
                var item=bubble.Instantiate()[0];
                item.EnableInClassList("mine",line.mine);
                Avatar(item,contact.name,line.mine);
                item.Q<Label>("bubble").text=line.text;
                var stamp=item.Q<Label>("stamp");
                if(last==null || line.day!=last.day || line.minute-last.minute>=5)
                    stamp.text=$"第 {line.day} 天   {line.Time}";
                else Visible(stamp,false);
                body.Add(item);
                last=line;
            }
            reply.text=contact.question;
            Visible(footer,!string.IsNullOrEmpty(contact.question));
            Actions();
            body.schedule.Execute(()=>body.verticalScroller.value=body.verticalScroller.highValue);
        }

        void Send()
        {
            if(current==null || !data.messages.Reply(data,current))return;
            save();
            Open(current.booking,back.text,returnToPage);
        }

        void Actions()
        {
            links.Clear();
            var guest=data.bookings.Find(b=>b.id==current.booking);
            state.text=guest==null || guest.phase==Stay.Empty?"已离岛":words.state[(int)guest.phase];
            if(guest==null || guest.phase==Stay.Empty)
            {
                var previous=SeasonCatalog.Current.Find(current.visit);
                data.Ideas.Refresh();
                if(previous==null || data.season.completed.Contains(previous.id))return;
                if(previous.Construction!=null && data.season.plans.Contains(previous.id))action(links,"查看灵感",()=>idea(previous.id));
                if(data.season.returning.Contains(previous.id))
                    action(links,"去预约",hotel);
                else if(data.Ideas.CanRecall(previous))
                {
                    if(current.retryDay>data.day){state.text="明天再联系";return;}
                    action(links,"做好了，邀请回来",()=>{
                        if(!data.Ideas.Recall(previous))return;
                        save();
                        Open(current.booking,back.text,returnToPage);
                    });
                }
                return;
            }
            if(guest.phase>=Stay.Finished || guest.phase<Stay.InRoom)return;
            var offer=SeasonCatalog.Current.Find(guest.visit);
            if(offer==null)return;
            if(!guest.request)
            {
                action(links,"去找"+guest.name,()=>locate(guest));
                return;
            }
            action(links,data.trackedQuest==guest.id?words.untrack:words.track,()=>{
                data.trackedQuest=data.trackedQuest==guest.id?null:guest.id;
                save();
                Actions();
            });
            if(offer.Construction!=null)action(links,"查看灵感",()=>idea(offer.id));
            if(Array.IndexOf(FishingWaters.Shows,offer.target)>=0)
                action(links,"规划航线",()=>openIslandTab(1));
            if(offer.target is "cover" or "photo")
                action(links,"打开主页",()=>openIslandTab(3));
        }
    }
}
