using UnityEngine;

namespace PearlResort
{
    public sealed class ActorRecovery
    {
        readonly IGuestTerrain world;
        readonly System.Collections.Generic.IReadOnlyList<Booking> bookings;

        public ActorRecovery(IGuestTerrain world, System.Collections.Generic.IReadOnlyList<Booking> bookings)
        {
            this.world = world;
            this.bookings = bookings;
        }

        bool Clear(Vector3 p,Booking except)
        {
            if(world.Blocks(p))return false;
            foreach(var b in bookings)
                if(b!=except&&b.phase!=Stay.Empty&&Demonstration.Flat(p,b.position)<.58f)return false;
            return true;
        }
        bool Land(Vector3 origin,out Vector3 point,Booking guest)
        {
            for(int ring=1;ring<=3;ring++)
            for(int i=0;i<12;i++)
            {
                point=origin+Quaternion.Euler(0,i*30+ring*7,0)*Vector3.forward*(ring*.78f);
                point.y=world.HeightAt(point);
                if(point.y>=0&&Clear(point,guest))return true;
            }
            point=default;return false;
        }
        public bool Refuge(out Vector3 point,Booking guest)
        {
            for (int i = 0; i < 9; i++)
            {
                int n = (i + 4) % 9;
                if (!world.TryLobbyPoint(n % 3 - 1, 2.23f + n / 3 - 1, out point)) break;
                point += Vector3.up * .14f;
                if (Clear(point,guest)) return true;
            }
            return Land(new Vector3(-151,0,17),out point,guest);
        }
        public bool TryStand(Vector3 origin,out Vector3 point,Booking guest=null)=>
            Land(origin,out point,guest)||Refuge(out point,guest);
    }
}
