using System.Collections.Generic;
using PearlTide.Presentation;

namespace PearlResort
{
    // Index the offers once. Each island keeps its own receipts in plans and completed.
    internal sealed class GuestUnlocks
    {
        readonly Dictionary<string,List<(string visit,bool onAccept)>> sources = new();

        internal GuestUnlocks(VisitOffer[] offers)
        {
            foreach(var offer in offers)
            {
                if(offer.blueprint!=null)
                    foreach(var key in offer.blueprint)Add(key,offer.id,true);
                foreach(var key in offer.Thanks())Add(key,offer.id,false);
            }
        }

        void Add(string key,string visit,bool onAccept)
        {
            if(!sources.TryGetValue(key,out var list))sources.Add(key,list=new());
            list.Add((visit,onAccept));
        }

        internal bool Allows(IslandSeason season,string key)
        {
            if(string.IsNullOrEmpty(key) || !sources.TryGetValue(key,out var list))return true;
            foreach(var source in list)
                if(season.completed.Contains(source.visit) ||
                    (source.onAccept && season.plans.Contains(source.visit)))return true;
            return season.presets.Contains(key);
        }

        internal static string Names(IEnumerable<string> keys,IslandSeason onlyNew=null)
        {
            if(keys==null)return string.Empty;
            var names=new List<string>();
            foreach(var key in keys)
            {
                if(onlyNew!=null && SeasonCatalog.Current.Unlocks.Allows(onlyNew,key))continue;
                names.Add(GameText.Get(key.StartsWith("finish.",System.StringComparison.Ordinal)?key:"item."+key));
            }
            return string.Join("、",names);
        }
    }
}
