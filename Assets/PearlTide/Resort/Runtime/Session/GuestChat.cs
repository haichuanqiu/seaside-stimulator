using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // A contact survives checkout. Booking IDs keep replies tied to this stay.
    [Serializable] public sealed class GuestChat
    {
        [Serializable] public sealed class Line
        {
            public string text;
            public int day, minute;
            public bool mine;
            internal string Time => $"{minute/60:00}:{minute%60:00}";
        }

        [Serializable] public sealed class Conversation
        {
            public string name, booking, visit;
            public int retryDay;
            public int unread;
            public List<Line> lines=new();
            internal Line Last=>lines[^1];
            public string question,answer;
        }

        public List<Conversation> contacts=new();
        [NonSerialized] internal int revision;
        internal Conversation Find(string id)=>contacts.Find(c=>c.booking==id);

        void Send(Island island,Conversation c,string text,bool mine=false)
        {
            contacts.Remove(c);
            contacts.Insert(0,c);
            c.lines.Add(new Line{text=text,day=island.day,minute=Mathf.Clamp(Mathf.FloorToInt(island.hour*60),0,1439),mine=mine});
            if(!mine)c.unread++;
            revision++;
        }

        Conversation Start(Booking guest)
        {
            var c=contacts.Find(x=>x.name==guest.name)??new Conversation{name=guest.name};
            c.booking=guest.id;
            c.visit=guest.visit;
            c.retryDay=0;
            return c;
        }

        internal void Arrive(Island island,Booking guest)
        {
            if(Find(guest.id)!=null)return;
            var c=Start(guest);
            string hello=c.lines.Count>0?"我又来啦，刚下船！":guest.visit switch {
                "dinner"=>"刚下船，码头这边的风好舒服！",
                "lounge"=>"我到码头了！这次带了两本书，终于有空读了。",
                "corner"=>"到啦！从船上看，你们的水屋真漂亮。",
                "sunset"=>"刚下船，今天的晚霞一定很好看。",
                "garden"=>"我到了！还好，船上的风没吹坏我的花。",
                _=>"我到码头啦！先去办入住，待会儿见。"
            };
            Send(island,c,hello);
            c.question="欢迎上岛！";
            c.answer="谢谢！一上岸就觉得这趟来对了。";
        }

        internal void CheckIn(Island island,Booking guest)
        {
            var offer=SeasonCatalog.Current.Find(guest.visit);
            if(guest.request)
                Post(island,guest,"我安顿好啦！好想看看你做的东西。","这就来接你。","好呀，等你！");
            else if(offer==null)
                Post(island,guest,"我安顿好啦，准备去海边走走。","祝你玩得开心！","谢谢，今天打算一直逛到日落。");
            else
                Post(island,guest,offer.chat,"好呀，我去找你！","好呀，见面聊！");
        }

        internal void Plan(Island island,Booking guest)
        {
            var offer=SeasonCatalog.Current.Find(guest.visit);
            if(offer==null)return;
            Post(island,guest,"刚才聊的事，你有想法了吗？","有啦，我把灵感记下来了。","真期待！做好了记得叫我。");
        }

        internal void ReturnInvite(Island island,Conversation c,bool accepted)
        {
            c.question=c.answer=null;
            Send(island,c,"你说的那个我做好啦，要不要回来看看？",true);
            Send(island,c,accepted?"好啊！帮我留个房间吧，我再来住几天。":"今天走不开，明天再问我好吗？");
            c.retryDay=accepted?0:island.day+1;
            Read(c);
        }

        internal void Thank(Island island,Booking guest)
        {
            var offer=SeasonCatalog.Current.Find(guest.visit);
            string gifts=GuestUnlocks.Names(offer?.Thanks());
            Post(island,guest,(offer?.thanksChat??"今天玩得好开心，谢谢你！")+
                (gifts.Length>0?"\n送你一份小礼物："+gifts+"。":""),"下次再一起玩！","说好啦！");
        }

        internal void Leave(Island island,Booking guest)=>
            Post(island,guest,"我去码头坐船了，谢谢这几天的照顾！","一路顺风！","下次见！");

        void Post(Island island,Booking guest,string text,string reply,string response)
        {
            if(string.IsNullOrEmpty(text))return;
            var c=Find(guest.id);
            // A guest diverted to the hall during pier repairs can check in
            // without passing the normal docking point.
            if(c==null && guest.phase==Stay.InRoom)c=Start(guest);
            if(c==null)return;
            Send(island,c,text);
            c.question=reply;
            c.answer=response;
        }

        internal bool Reply(Island island,Conversation c)
        {
            if(string.IsNullOrEmpty(c.question)||!contacts.Contains(c))return false;
            Send(island,c,c.question,true);
            Send(island,c,c.answer);
            c.question=c.answer=null;
            Read(c);
            return true;
        }

        internal void Read(Conversation c)
        {
            if(c.unread==0)return;
            c.unread=0;
            revision++;
        }
    }
}
