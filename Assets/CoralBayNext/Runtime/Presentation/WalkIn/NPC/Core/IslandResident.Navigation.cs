using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandResident
    {
        uint routeVersion;

        internal void StopRoute()
        {
            routeVersion++;
            if (agent && agent.isOnNavMesh) agent.ResetPath();
        }

        bool TrySetRoute(Vector3 target, float radius)
        {
            if (!agent.isOnNavMesh || !IslandResidents.Sample(target, radius, out var p)) return false;
            var path = new NavMeshPath();
            if (!agent.CalculatePath(p, path) || path.status != NavMeshPathStatus.PathComplete || !agent.SetPath(path)) return false;
            routeVersion++;
            return true;
        }

        IEnumerator FollowRoute(System.Func<bool> stillOwnsRoute)
        {
            if (stillOwnsRoute != null && !stillOwnsRoute()) yield break;
            uint version = routeVersion;
            arrived = false;
            float stalled = 0, best = float.PositiveInfinity;
            while (agent.isOnNavMesh && agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .1f)
            {
                if (version != routeVersion) yield break;
                if (stillOwnsRoute != null && !stillOwnsRoute()) { StopRoute(); yield break; }
                if (agent.remainingDistance < best - .15f) { best = agent.remainingDistance; stalled = 0; }
                if ((stalled += Delta) > 6f) { agent.ResetPath(); yield break; }
                yield return null;
            }
            if (version != routeVersion) yield break;
            if (stillOwnsRoute != null && !stillOwnsRoute()) { StopRoute(); yield break; }
            arrived = agent.isOnNavMesh && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + .1f);
            if (agent.isOnNavMesh) agent.ResetPath();
        }

        IEnumerator FollowWaypoints(System.Func<bool> stillValid, Vector3[] points)
        {
            crossing = true;
            try
            {
                foreach (var point in points)
                {
                    if (!stillValid()) yield break;
                    yield return Cross(point, stillValid);
                }
            }
            finally { crossing = false; }
        }

        IEnumerator Cross(Vector3 destination, System.Func<bool> stillValid = null)
        {
            look = destination - visual.position;
            while ((destination - visual.position).sqrMagnitude > .003f)
            {
                if (stillValid != null && !stillValid()) yield break;
                visual.position = Vector3.MoveTowards(visual.position, destination, Delta * agent.speed);
                yield return null;
            }
        }
    }
}
