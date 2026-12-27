namespace PearlResort
{
    // The visit owns movement. This task owns consent, eligibility, timing and rewards.
    internal static class GuestWish
    {
        public static bool Accept(Island island, Booking guest)
        {
            var offer=SeasonCatalog.Current.Find(guest?.visit);
            if (offer==null || island.season.completed.Contains(offer.id) ||
                !island.bookings.Contains(guest) || !WishRules.Accept(guest))return false;
            if (!island.season.plans.Contains(offer.id))
            {
                island.season.plans.Add(offer.id);
                ResortPayments.GrantAllowance(island,offer.allowance);
            }
            island.Ideas.Listen(offer);
            island.messages.Plan(island,guest);
            island.trackedQuest = guest.id;
            return true;
        }

        public static bool CanLead(Island island, Booking guest) =>
            WishRules.CanLead(guest) && island.Follower == null && island.bookings.Contains(guest) &&
            island.Ideas.Ready(guest.visit);

        // Called only by the outing after the selected object has been used.
        public static bool CompleteExperience(Island island, Booking guest, string target)
        {
            if(guest==null || island.Follower!=guest)return false;
            var offer=SeasonCatalog.Current.Find(guest.visit);
            if(offer==null || offer.target!=target || !island.season.Finish(guest))return false;
            island.escort=null;
            guest.request=false;
            guest.phase=Stay.Finished;
            guest.usingId=null;
            island.Ideas.Finish(offer);
            island.messages.Thank(island,guest);
            island.facilities.Release(guest);
            if(island.trackedQuest==guest.id)island.trackedQuest=null;
            ResortPayments.PayVisit(island);
            return true;
        }

        public static bool Pause(Island island, Booking guest)
        {
            if (island.Follower!=guest || !WishRules.Interrupt(guest, true)) return false;
            if (island.escort == guest) island.escort = null;
            return true;
        }

    }
}
