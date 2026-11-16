using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Reuses the caller's buffer and defines the shared room-membership rule for all derived geometry.
    internal static class HouseRoomQuery
    {
        public static void GetOtherRooms(HouseBlockView host,List<HouseBlockView> buffer)
        {
            buffer.Clear();if(!host||host.openPavilion)return;
            var house=host.GetComponentInParent<HouseView>();if(!house)return;
            house.GetComponentsInChildren(true,buffer);
            for(int i=buffer.Count-1;i>=0;i--)
            {
                var room=buffer[i];if(!room||room==host||room.openPavilion||room.floorIndex!=host.floorIndex)buffer.RemoveAt(i);
            }
        }
    }
}
