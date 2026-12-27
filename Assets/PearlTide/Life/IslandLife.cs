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
    public sealed class IslandLife
    {
        public const int StaySeconds = 240, GrowSeconds = 180;
        readonly PassportFile file;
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
            file = new PassportFile(folder);
            if (!file.Exists)
            {
                book=new Passport{coins=initial};
                book.shores.Add(new Shore{id=FirstIsland});
                ArriveAtHome=true;
                Flush();
            }
            else
            {
                book=file.Read();
                if(book==null || book.version!=1 || book.shores==null || !Owns(FirstIsland) ||
                    book.rack==null || book.cultivars==null || book.stamps==null || book.glowing==null)
                    throw new InvalidDataException("无法读取旅行护照，已保留原文件。");
            }
        }
        public void OpenCreativeIslands(IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                var shore = At(id);
                if (shore == null) book.shores.Add(shore = new Shore { id=id });
                shore.started = shore.mature = true;
                shore.growth = GrowSeconds;
            }
            book.tutorial = book.hybrid = book.glow = true;
            for (int a=0; a<4; a++)
                for (int b=a+1; b<4; b++)
                {
                    int product=Pair(a,b);
                    if (product>4 && !Known(product)) book.cultivars.Add(product);
                }
            Flush();
        }

        bool discarded;
        public void DiscardSession() => discarded=true;
        public void Flush()
        {
            if(!discarded)file.Write(book);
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
            Commit(()=>{PassportPayments.Purchase(book, price);book.shores.Add(new Shore{id=id});});
            return true;
        }
        public void Begin() { if(!Tutorial) Commit(()=>book.tutorial=true); }
        public bool PublishOnce(string island,string key,long amount,int views,int guests,DateTime now)
        {
            var s=At(island);
            if(s==null||HasReceipt(key)||amount<0)return false;
            Commit(()=>{book.stamps.Add(key);PassportPayments.Credit(book, amount);s.views+=views;s.bookings+=guests;});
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
            int reward=unseen.Count*PassportPayments.Survey;
            Commit(()=>{PassportPayments.Credit(book, reward);book.stamps.AddRange(unseen);});
            return reward;
        }
        public bool BeginDive(string id)
        {
            var s=At(id);
            if(s==null||s.started)return false;
            Commit(()=>{s.started=true;PassportPayments.Credit(book, PassportPayments.FirstDive);});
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
            Commit(()=>{s.hosted=true;PassportPayments.Credit(book, PassportPayments.Welcome);});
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
            Commit(()=>{PassportPayments.Credit(book, PassportPayments.Wish);s.welcome++;s.satisfied=false;s.request=(s.request+1)%5;});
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
                    s.stay-=StaySeconds;s.bookings++;s.visits++;PassportPayments.Credit(book, PassportPayments.Stay);
                    // Requests persist until collected or explicitly passed on the letter.
                });
                report=$"客船离港，收到住宿费 {PassportPayments.Stay} 贝币";
            }
            if (CoralNursery.Advance(book.rack, dt))
            {
                Flush();
                report = "苗架有新珊瑚成熟了，打开育苗收取";
            }
            foreach(var reef in book.shores)
            {
                if(!reef.started||reef.mature)continue;
                reef.growth+=dt;
                if(reef.growth<GrowSeconds)continue;
                Commit(()=>{
                    reef.mature=true;PassportPayments.Credit(book, PassportPayments.Reef);
                    if(reef.id=="firefly-cove")book.glow=true;
                });
                report=$"珊瑚长成了！新景观已收入建造手册  ·  +{PassportPayments.Reef} 贝币";
            }
            return report;
        }
        public const int Incubation=CoralNursery.Incubation;
        public bool Known(int type)=>type==4?Hybrid:book.cultivars.Contains(type);
        public Cutting Cell(int index)=>book.rack.Find(c=>c.cell==index);
        public static int Pair(int a,int b) => CoralNursery.Pair(a,b);
        public bool Plant(string id,int a,int b,int cell)
        {
            if (!Owns(id) || Cell(cell) != null) return false;
            var cutting = CoralNursery.Create(id, a, b, cell, Grown);
            if (cutting == null) return false;
            Commit(() => book.rack.Add(cutting));
            return true;
        }
        public bool Polish(string id,int cell,float dt)
        {
            var cutting = Cell(cell);
            if (!CoralNursery.Care(cutting, id, dt)) return false;
            Commit(() => CoralNursery.Clean(cutting));
            return true;
        }
        public bool Harvest(int cell)
        {
            var c=Cell(cell);
            if(c==null||c.age<Incubation)return false;
            Commit(()=>{
                if(!Known(c.product))
                {
                    if(c.product==4)book.hybrid=true;else book.cultivars.Add(c.product);
                    PassportPayments.Credit(book, PassportPayments.NewCultivar);
                }
                book.rack.Remove(c);
            });
            return true;
        }
    }
}
