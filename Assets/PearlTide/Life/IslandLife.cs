using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PearlTide.Life
{
    // Only player experiences cross the boundary. No editor, node, layout or scene references.
    public enum Experience { Swim, Dinner, Photograph, Ride, Bathe }
    [Serializable] public sealed class Shore
    {
        public string id;
        public int bookings, views, visits, welcome;
        public float stay, growth;
        public bool started, brushed, mature, satisfied, hosted;
        public int polish;
        public float brush;
        public int VisitsToReef => Mathf.Clamp(polish,0,3);
        public int request;
    }
    [Serializable] public sealed class Passport
    {
        public int version = 1;
        public long coins;
        public List<Shore> shores = new();
        public List<string> stamps = new();
        public bool hybrid, tutorial, glow;
        public List<Cutting> rack=new();
        public List<int> cultivars=new();
        public List<string> glowing = new();
    }

    // A single durable commit covers an award and its receipt. Save only this passport.
    public sealed partial class IslandLife
    {
        public const int StaySeconds = 240, GrowSeconds = 180;
        readonly string path;
        Passport book;
        public long Wallet => book.coins;
        public bool Tutorial => book.tutorial;
        public bool Hybrid => book.hybrid;
        public bool DinnerPlan=>book.shores.Exists(s=>s.welcome>0||s.request==1);
        public bool Glow => book.glow;
        public bool Lit(string id) => book.glowing.Contains(id);
        public event Action Changed;
        public Shore At(string id) => book.shores.Find(s=>s.id==id);
        public bool Owns(string id) => At(id)!=null;
        public bool HasReceipt(string key) => book.stamps.Contains(key);
        public bool Grown(string id) => At(id)?.mature==true;
        public const string FirstIsland="crescent";
        public bool ArriveAtHome {get;}
        public bool CanCross => Grown("postmark") && Grown("blue-bay") && !Hybrid;
        public int Stamps => book.shores.FindAll(s=>s.mature).Count + (Hybrid?1:0)+book.cultivars.Count;

        public IslandLife(string folder, long initial)
        {
            Directory.CreateDirectory(folder);
            path=Path.Combine(folder,"passport.json");
            if (!File.Exists(path))
            {
                book=new Passport{coins=initial};
                book.shores.Add(new Shore{id=FirstIsland});
                ArriveAtHome=true;
                Flush();
            }
            else
            {
                book=JsonUtility.FromJson<Passport>(File.ReadAllText(path));
                if(book==null || book.version!=1 || book.shores==null || (!Owns(FirstIsland) && !Owns("postmark")))
                    throw new InvalidDataException("无法读取旅行护照，已保留原文件。");
                book.rack??=new();
                book.cultivars??=new();
                // Before the Moon Island start, save slots always owned Postmark.
                if(!Owns(FirstIsland))
                {
                    ArriveAtHome=book.shores.Count==1;
                    book.shores.Add(new Shore{id=FirstIsland});
                    Flush();
                }
            }
        }
        public void Flush()
        {
            var temp=path+".tmp";
            File.WriteAllText(temp,JsonUtility.ToJson(book,true));
            if(File.Exists(path)) File.Replace(temp,path,path+".bak");
            else File.Move(temp,path);
        }
        void Commit(Action change)
        {
            var before=JsonUtility.ToJson(book);
            try {change();Flush();}
            catch {book=JsonUtility.FromJson<Passport>(before);throw;}
            Changed?.Invoke();
        }
        public bool Buy(string id,int price)
        {
            if(Owns(id)||price<0||Wallet<price||string.IsNullOrEmpty(id))return false;
            Commit(()=>{book.coins-=price;book.shores.Add(new Shore{id=id});});
            return true;
        }
        public void Begin() { if(!Tutorial) Commit(()=>book.tutorial=true); }
        public bool PublishOnce(string island,string key,long amount,int views,int guests,DateTime now)
        {
            var s=At(island);
            if(s==null||HasReceipt(key)||amount<0)return false;
            Commit(()=>{book.stamps.Add(key);book.coins+=amount;s.views+=views;s.bookings+=guests;});
            return true;
        }
        public int Survey(string id,IEnumerable<string> sites)
        {
            if(!Owns(id))return 0;
            var unseen=new HashSet<string>();
            foreach(var site in sites)
            {
                var key="nature/"+id+"/"+site;
                if(!HasReceipt(key))unseen.Add(key);
            }
            if(unseen.Count==0)return 0;
            int reward=unseen.Count*120;
            Commit(()=>{book.coins+=reward;book.stamps.AddRange(unseen);});
            return reward;
        }
        public bool BeginDive(string id)
        {
            var s=At(id);
            if(s==null||s.started)return false;
            Commit(()=>{s.started=true;book.coins+=150;});
            return true;
        }
        public bool Tend(string id,float seconds)
        {
            var s=At(id);
            if(s==null||!s.started||s.brushed||s.mature||seconds<=0)return false;
            s.brush+=Mathf.Min(.1f,seconds);
            if(s.brush<1.25f)return false;
            Commit(()=>{
                s.brush=0;s.polish++;
                if(s.polish>=3)s.brushed=true;
                s.growth=Mathf.Min(GrowSeconds,s.growth+30);
            });
            return true;
        }
        public void ToggleGlow(string id)
        {
            if(Glow&&Owns(id))Commit(()=>{if(!book.glowing.Remove(id))book.glowing.Add(id);});
        }
        public bool Witness(string id,Experience action)
        {
            var s=At(id);
            if(s==null||s.satisfied||s.request!=(int)action)return false;
            Commit(()=>s.satisfied=true);
            return true;
        }
        public bool Welcome(string id)
        {
            var s=At(id);
            if(s==null||s.hosted)return false;
            Commit(()=>{s.hosted=true;book.coins+=180;});
            return true;
        }
        public void Pass(string id)
        {
            var s=At(id);
            if(s!=null&&!s.satisfied)Commit(()=>s.request=(s.request+1)%5);
        }
        public void Redeem(string id)
        {
            var s=At(id);
            if(s==null||!s.satisfied)return;
            Commit(()=>{book.coins+=350;s.welcome++;s.satisfied=false;s.request=(s.request+1)%5;});
        }
        // Visitors leave automatically. A completed wish is kept until the host claims it.
        public string Advance(string id,float dt,bool ferry=true)
        {
            var s=At(id);
            if(s==null||dt<=0)return null;
            if(ferry)s.stay+=dt;
            string report=null;
            if(s.stay>=StaySeconds)
            {
                Commit(()=>{
                    s.stay-=StaySeconds;s.bookings++;s.visits++;book.coins+=250;
                    // Requests persist until collected or explicitly passed on the letter.
                });
                report="客船离港，收到住宿费 250 贝币";
            }
            foreach(var c in book.rack)
            {
                if(c.age>=Incubation)continue;
                c.age=Math.Min(Incubation,c.age+dt);
                if(c.age>=Incubation){Flush();report="苗架有新珊瑚成熟了，打开育苗收取";}
            }
            foreach(var reef in book.shores)
            {
                if(!reef.started||reef.mature)continue;
                reef.growth+=dt;
                if(reef.growth<GrowSeconds)continue;
                Commit(()=>{
                    reef.mature=true;book.coins+=250;
                    if(reef.id=="firefly-cove")book.glow=true;
                });
                report="珊瑚长成了！新景观已收入建造手册  ·  +250 贝币";
            }
            return report;
        }
    }
}
