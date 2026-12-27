using System;
using System.Collections.Generic;
using PearlTide.Presentation;
using UnityEngine;

namespace PearlResort
{
    // One subscription per promise. A blueprint can notify many different visitors.
    // Only promises and RSVPs are saved. Availability comes from live scene objects.
    internal sealed class GuestIdeas
    {
        readonly Island island;
        sealed class Subscription
        {
            internal readonly VisitOffer blueprint;
            internal readonly HashSet<string> visits=new();
            internal Subscription(VisitOffer offer)=>blueprint=offer;
        }
        readonly Dictionary<string,Subscription> listeners = new();
        readonly HashSet<string> ready = new();
        Func<VisitOffer,bool> available;
        internal GuestIdeas(Island island) => this.island=island;

        internal void Bind(Func<VisitOffer,bool> probe)
        {
            available=probe;
            listeners.Clear();
            ready.Clear();
            foreach(var id in island.season.plans)
                if(SeasonCatalog.Current.Find(id) is VisitOffer offer) Listen(offer);
            Refresh();
        }

        internal void Listen(VisitOffer offer)
        {
            if(island.season.completed.Contains(offer.id))return;
            if(!listeners.TryGetValue(offer.BlueprintId,out var group))
                listeners.Add(offer.BlueprintId,group=new Subscription(offer));
            if(group.visits.Add(offer.id))Refresh(group);
        }

        internal void Refresh()
        {
            foreach(var group in listeners.Values)Refresh(group);
        }

        void Refresh(Subscription group)
        {
            if(available==null || group.visits.Count==0)return;
            bool found=available(group.blueprint);
            foreach(var id in group.visits)
            {
                if(!found){ready.Remove(id);continue;}
                ready.Add(id);
            }
        }

        internal bool Ready(string visit) => visit!=null && ready.Contains(visit);
        internal void Finish(VisitOffer offer)
        {
            if(listeners.TryGetValue(offer.BlueprintId,out var group))group.visits.Remove(offer.id);
            ready.Remove(offer.id);
            island.season.returning.Remove(offer.id);
        }

        internal bool CanRecall(VisitOffer offer) => offer!=null && Ready(offer.id) &&
            !island.season.completed.Contains(offer.id) && !island.season.returning.Contains(offer.id) &&
            !island.bookings.Exists(b=>b.name==offer.name && b.phase!=Stay.Empty);

        internal bool Recall(VisitOffer offer)
        {
            Refresh();
            if(!CanRecall(offer))return false;
            var contact=island.messages.contacts.Find(c=>c.visit==offer.id);
            if(contact==null || contact.retryDay>island.day)return false;
            // A busy guest can be asked again the following day. Never roll twice.
            bool accepted=contact.retryDay>0 || UnityEngine.Random.value<.85f;
            island.messages.ReturnInvite(island,contact,accepted);
            if(accepted)island.season.returning.Add(offer.id);
            return true;
        }
    }
}
