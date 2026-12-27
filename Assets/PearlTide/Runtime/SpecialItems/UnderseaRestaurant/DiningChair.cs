using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class DiningChair : WalkSeat
    {
        public bool ReserveVisitor(Component actor)=>Reserve(actor);
        public static DiningChair FreeSeat(Component actor,Transform island)
        {
            DiningChair selected=null;
            int count=0;
            foreach(var item in Items)
                if(item is DiningChair chair && chair && chair.transform.IsChildOf(island) &&
                    chair.AvailableTo(actor) && Random.Range(0,++count)==0)selected=chair;
            return selected;
        }
        public float height=.47f;
        public string label="item.restaurant-chair";
        public override string SeatName => GameText.Get(label);
        public override Vector3 UsePosition => transform.TransformPoint(Vector3.up * height);
        internal static event System.Action<bool> Served;
        static SupperTable invitation;
        static float until;
        internal static bool TryInvite(IslandResident visitor, System.Func<ResidentActivity,bool> select)
        {
            if(Time.time>=until || !invitation)return false;
            foreach(var item in Items)
            {
                if(item is DiningChair chair && chair.AvailableTo(visitor) && SupperTable.Serving(chair)==invitation && select(chair))
                {until=0;return true;}
            }
            return false;
        }
        protected override void OnBegin()
        {
            base.OnBegin();
            var table=SupperTable.Serving(this);
            if(!table)return;
            bool guest=User is IslandResident;
            if(!guest){invitation=table;until=Time.time+55;}
            Served?.Invoke(guest);
        }
    }
}
