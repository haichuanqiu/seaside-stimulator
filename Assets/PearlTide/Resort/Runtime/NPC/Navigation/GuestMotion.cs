using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // One route cursor per visitor. A changed terrain revision invalidates only the cached route.
    public sealed class GuestMotion
    {
        readonly IGuestTerrain world;
        readonly FacilityRoutes paths;
        readonly Func<Vector3,Vector3> ground;
        readonly Booking ticket;
        int revision = -1, index;
        List<Vector3> route;
        bool ferryRoute;
        string routeKey;
        Vector3 destination;
        float nextRoute;
        public bool HasRoute => route != null;
        public bool HasDestination => routeKey != null;
        public Vector3 Direction { get; private set; }

        public GuestMotion(IGuestTerrain world, FacilityRoutes paths, Booking ticket, Func<Vector3,Vector3> ground)
        {
            this.world = world;
            this.paths = paths;
            this.ticket = ticket;
            this.ground = ground;
        }

        public void Face(Vector3 direction) => Direction = direction.normalized;

        public void ClearRoute()
        {
            Direction = Vector3.zero;
            nextRoute = 0;
            ticket.transfer=false;routeKey=null;route=null;
            paths.Forget(ticket);
        }
        public bool Walk(string key,Vector3 to,float dt,bool optional=false)
        {
            Direction = Vector3.zero;
            if(paths.teaching==ticket)return false;
            if(routeKey!=key||revision!=world.Revision||destination!=to||route==null&&!paths.Failed(ticket))
            {
                routeKey=key;revision=world.Revision;index=0;destination=to;
                route=paths.Find(ticket,key,to,optional,out ferryRoute);
                ticket.transfer=false;
            }
            if(route==null)return false;
            if(index==route.Count)return true;
            var goal=route[index];goal.y=ticket.position.y;
            var delta=goal-ticket.position;
            Direction=delta.normalized;
            ticket.position=ground(ticket.position+Vector3.ClampMagnitude(delta,dt*2.15f));
            // A thin gap between colliders must not summon a boat on a walking route.
            bool water=ticket.position.y<FacilityRoutes.WaterLine;
            ticket.transfer=water && ferryRoute;
            if(water)ticket.position.y=ferryRoute ? .4f : route[index].y;
            if(delta.magnitude<=dt*2.15f+.001f)index++;
            return index==route.Count;
        }
        public void Follow(Vector3 player,float dt)
        {
            Direction = Vector3.zero;
            var delta=player-ticket.position;
            delta.y=0;
            if(delta.sqrMagnitude<1.15f*1.15f)
            {
                if(routeKey!=null)ClearRoute();
                return;
            }
            // Reuse the walkable path between samples instead of searching every frame.
            nextRoute-=dt;
            if(routeKey==null || revision != world.Revision || (nextRoute<=0 && (route==null || index>=route.Count || (destination-player).sqrMagnitude>.36f)))
            {
                nextRoute=.4f;
                routeKey=null;
                destination=player;
            }
            if(routeKey!=null && route==null && revision==world.Revision)return;
            Walk("escort",destination,dt*(delta.sqrMagnitude>16?2.5f:1.55f),true);
        }

    }
}
