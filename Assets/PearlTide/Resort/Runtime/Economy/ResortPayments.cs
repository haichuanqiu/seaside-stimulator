namespace PearlResort
{
    internal static class ResortPayments
    {
        const int VisitReward = 1200, Shell = 90, Fish = 160, Stay = 900;

        internal static int Price(Item item) => item == Item.Rack ? 180 : item == Item.Rock ? 120 : 0;
        internal static void CheckOut(Island island)
        {
            island.money += Stay;
            island.season.sales += Stay;
        }
        // A preparation grant is paid once per plan and does not count as hotel revenue.
        internal static void GrantAllowance(Island island, int amount)
        {
            if(amount>0)island.money+=amount;
        }
        internal static int CatchValue(Island island)=>island.shells*Shell+island.fish*Fish;
        internal static int SellCatch(Island island)
        {
            int value=CatchValue(island);
            if(value<=0)return 0;
            island.money+=value;
            island.shells=island.fish=0;
            System.Array.Clear(island.season.catchByKind, 0, 3);
            return value;
        }
        internal static void PayVisit(Island island) { island.money += VisitReward; island.season.sales += VisitReward; }
    }
}
