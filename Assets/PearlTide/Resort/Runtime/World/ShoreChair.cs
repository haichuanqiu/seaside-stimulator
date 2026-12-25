using PearlTide.Presentation;
using UnityEngine;

namespace PearlResort
{
    // Freestanding furniture from the resort catalog has no construction component.
    public sealed class ShoreChair : WalkSeat
    {
        Plot plot;
        Island island;
        float height;
        bool recliner;
        public override bool CanHostResident=>false;
        public override bool Configured=>plot!=null && plot.model==gameObject && !island.bookings.Exists(Reserved);
        bool Reserved(Booking guest)=>guest.phase!=Stay.Empty && (guest.usingId==plot.id || guest.invitedSeat==plot.id);
        public override string SeatName=>recliner?"躺椅":"座椅";
        public override WalkMotion Motion=>recliner?WalkMotion.Lie:WalkMotion.Sit;
        public override Vector3 Direction=>recliner?-transform.forward:transform.forward;
        public override Vector3 UsePosition=>transform.TransformPoint(0,height,recliner?.14f:0);
        public override Vector3 RiderHips=>Seat+Vector3.up*.13f;
        public override Quaternion RiderRotation=>base.RiderRotation*Quaternion.Euler(recliner?17:0,0,0);
        protected override void OnBegin()=>plot.seated=true;
        protected override void OnEnd()=>plot.seated=false;

        internal static void Attach(GameObject root,Plot item,Island data)
        {
            var kind=item.kind;
            if(kind==Kind.LoungeSofa)
            {
                // The resort's baked crescent has a straight return at its left end.
                void Place(float x,float z,float yaw,int number)
                {
                    var anchor=new GameObject("Crescent seat").transform;
                    anchor.SetParent(root.transform,false);
                    anchor.SetLocalPositionAndRotation(new Vector3(x,.44f,z),Quaternion.Euler(0,yaw,0));
                    anchor.gameObject.AddComponent<CurveSeat>().number=number;
                }
                Place(-1.15f,-.78f,90,1);Place(-1.10f,0,110,2);Place(-.56f,.57f,145,3);
                Place(.20f,.73f,190,4);Place(.98f,.40f,222,5);
                return;
            }
            var furnishing=data.facilities.rules.Get(kind);
            bool lie=kind==Kind.Chair||kind==Kind.LoungeRecliner;
            if(!lie && kind!=Kind.DeskChair && furnishing?.sit!=true)return;
            var seat=root.AddComponent<ShoreChair>();
            seat.plot=item;
            seat.island=data;
            seat.recliner=lie;
            seat.height=kind switch {
                Kind.Chair=>.49f, Kind.LoungeRecliner=>.46f, Kind.DeskChair=>.43f, _=>furnishing.size.y
            };
        }
    }
}
