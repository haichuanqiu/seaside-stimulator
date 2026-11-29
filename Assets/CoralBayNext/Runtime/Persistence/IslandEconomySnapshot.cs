namespace CoralBayNext.Presentation
{
    // A value snapshot cannot mutate the player's economy or create an account as a side effect.
    public readonly struct IslandEconomySnapshot
    {
        public string IslandId {get;}
        public double IncomePerMinute {get;}
        public double Unclaimed {get;}
        public long Views {get;}
        public long Bookings {get;}
        public IslandEconomySnapshot(string islandId,double incomePerMinute,double unclaimed,long views=0,long bookings=0)
        {IslandId=islandId;IncomePerMinute=incomePerMinute;Unclaimed=unclaimed;Views=views;Bookings=bookings;}
    }
}
