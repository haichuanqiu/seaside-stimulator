using System;
using UnityEngine;

namespace PearlResort
{
    public enum Stay { Empty, Sailing, Arriving, InRoom, Finished=6, Leaving }

    [Serializable] public class Booking
    {
        public int arrival, departure, leg;
        public string id,roomId,visit;
        public string usingId;
        public bool waitHere;
        public bool waiting, sleeping, leisure;
        [NonSerialized] public bool transfer;
        public string name;
        public Vector3 position;
        public Stay phase;
        public bool request;
        public Vector3 seaStart;
        public bool BeforeBoat(int day, float hour)=>phase==Stay.Sailing&&(day<arrival||day==arrival&&hour<13.75f);
    }

}
