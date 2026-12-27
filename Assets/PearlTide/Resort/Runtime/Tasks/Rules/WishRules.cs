namespace PearlResort
{
    // Only transitions of one request. Scene availability and payouts are checked by the caller.
    public static class WishRules
    {

        public static bool Accept(Booking guest)
        {
            if (guest == null || guest.phase != Stay.InRoom || guest.request) return false;
            guest.request = true;
            return true;
        }

        public static bool CanLead(Booking guest) =>
            guest != null && guest.phase == Stay.InRoom && guest.request && !guest.waiting && !guest.sleeping;

        public static bool Interrupt(Booking guest, bool waitHere)
        {
            if (guest == null || !guest.request ||
                guest.phase!=Stay.InRoom) return false;
            guest.phase = Stay.InRoom;
            guest.waitHere = waitHere;
            guest.usingId = null;
            return true;
        }

    }
}
