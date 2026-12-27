using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    [Serializable] internal sealed class VisitOffer
    {
        public int level;
        public string id, name, title, message, thought, chat, thanksChat, target, gift, preparation;
        public string[] blueprint, rewards;
        public string BlueprintId => Construction ?? target;
        public string Construction => target switch {
            "restaurant-chair"=>"restaurant-chair", "dinner"=>"lesson-supper", "corner"=>"sea-house", "sofa"=>"ivory-sofa",
            "sunken"=>"sunken-court", "slide"=>"water-slide", "net"=>"overwater-hammock",
            "hammock"=>"hammock", "swing"=>"hanging-chair", "vine"=>"climbing-bougainvillea",
            _=>null
        };
        public int allowance;
        public IEnumerable<string> Thanks()
        {
            if(rewards!=null)foreach(var key in rewards)yield return key;
            if(!string.IsNullOrEmpty(gift))yield return gift;
        }
        public bool requiredForUpgrade;
        public bool Teaching => requiredForUpgrade;
        public string Badge => Teaching ? "★ " : "✦ ";
    }

    [Serializable] internal sealed class SeasonCatalog
    {
        public string[] levels;
        public int[] sales;
        public VisitOffer[] guests;
        static SeasonCatalog active;
        GuestUnlocks unlocks;
        internal GuestUnlocks Unlocks => unlocks ??= new GuestUnlocks(guests);
        internal static SeasonCatalog Current => active ??= JsonUtility.FromJson<SeasonCatalog>(
            Resources.Load<TextAsset>("PearlResort/Seasons").text);
        public VisitOffer Find(string id)
        {
            if(string.IsNullOrEmpty(id))return null;
            foreach(var offer in guests)if(offer.id==id)return offer;
            return null;
        }
        bool CanBook(Island island, VisitOffer offer) =>
            offer.level<=island.Level && !island.season.completed.Contains(offer.id) &&
            (!island.season.plans.Contains(offer.id) || island.season.returning.Contains(offer.id)) &&
            !island.bookings.Exists(b=>b.visit==offer.id || b.name==offer.name);

        public IEnumerable<VisitOffer> Available(Island island)
        {
            foreach(var offer in guests)
                if(CanBook(island,offer))
                    yield return offer;
        }
        public VisitOffer Offer(Island island, string name) => Array.Find(guests, g =>
            g.name == name && CanBook(island,g));
    }

    [Serializable] public sealed class IslandSeason
    {
        public int sales;
        public bool flower, giftCollected;
        public List<string> completed = new();
        public List<string> plans = new();
        public List<string> returning = new();
        public List<string> presets = new();
        [Serializable] public sealed class Shot { public string visit,photo; }
        public List<Shot> shots=new();
        public List<string> photos = new();
        public List<string> showcase = new();
        public long lastCredit;
        public int credit, displaySeconds;
        public int[] catchByKind = new int[3];
        public int[] schoolStock = new int[3];
        public List<SeaStop> route = new();
        public void RecordShot(string visit,string photo)
        {
            if(!plans.Contains(visit) || !photos.Contains(photo))return;
            shots.RemoveAll(s=>s.visit==visit);
            shots.Add(new Shot{visit=visit,photo=photo});
        }
        public void Validate()
        {
            if(shots==null || completed==null || plans==null || returning==null || presets==null || photos==null || showcase==null ||
                schoolStock?.Length!=3 || catchByKind?.Length!=3 || route==null ||
                route.Exists(stop=>stop==null || stop.site<0 || stop.site>=FishingWaters.Places.Length))
                throw new System.IO.InvalidDataException("岛屿经营数据无效，已保留原文件。");
        }
        public static int Slots(int level) => level < 4 ? 0 : 4 + Mathf.Clamp(level - 6, 0, 2);

        // Keep fractional minutes across visits. An empty page does not accrue back pay.
        public void Settle(long now)
        {
            if (now <= lastCredit) return;
            if (lastCredit <= 0 || showcase.Count == 0) { lastCredit = now; return; }
            int elapsed=(int)Math.Min(8*60*60,now-lastCredit);
            displaySeconds+=elapsed*showcase.Count;
            credit+=displaySeconds/60;
            displaySeconds%=60;
            lastCredit=now;
        }

        public bool Publish(string key, int level, long now,bool unlockedPicture=false)
        {
            if (!photos.Contains(key) && !unlockedPicture && !showcase.Contains(key)) return false;
            Settle(now);
            if (showcase.Remove(key)) return true;
            if (showcase.Count >= Slots(level)) return false;
            showcase.Add(key);
            return true;
        }

        public bool Finish(Booking guest)
        {
            var offer = SeasonCatalog.Current.Find(guest.visit);
            if (offer == null || completed.Contains(offer.id)) return false;
            completed.Add(offer.id);
            string reward=offer.gift;
            if(!string.IsNullOrEmpty(reward) && !presets.Contains(reward))presets.Add(reward);
            return true;
        }
    }

    [Serializable] public sealed class SeaStop
    {
        public int site;
        public int seconds = 5;
    }
}
