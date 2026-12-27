using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace PearlTide.Presentation
{
    internal sealed class IslandResidentNavigationController
    {
        readonly IslandResident _owner;
        internal IslandResidentNavigationController(IslandResident _owner) => this._owner = _owner;

        internal bool TrySetRoute(Vector3 target, float radius)
        {
            if (!_owner.agent.isOnNavMesh || !IslandResidents.Sample(target, radius, out var p)) return false;
            var path = new NavMeshPath();
            if (!_owner.agent.CalculatePath(p, path) || path.status != NavMeshPathStatus.PathComplete || !_owner.agent.SetPath(path)) return false;
            _owner.routeVersion++;
            return true;
        }

        internal IEnumerator FollowRoute(System.Func<bool> stillOwnsRoute)
        {
            if (stillOwnsRoute != null && !stillOwnsRoute()) yield break;
            uint version = _owner.routeVersion;
            _owner.arrived = false;
            float stalled = 0, best = float.PositiveInfinity;
            while (_owner.agent.isOnNavMesh && _owner.agent.hasPath && _owner.agent.remainingDistance > _owner.agent.stoppingDistance + .1f)
            {
                if (version != _owner.routeVersion) yield break;
                if (stillOwnsRoute != null && !stillOwnsRoute()) { _owner.StopRoute(); yield break; }
                if (_owner.agent.remainingDistance < best - .15f) { best = _owner.agent.remainingDistance; stalled = 0; }
                if ((stalled += _owner.Delta) > 6f) { _owner.agent.ResetPath(); yield break; }
                yield return null;
            }
            if (version != _owner.routeVersion) yield break;
            if (stillOwnsRoute != null && !stillOwnsRoute()) { _owner.StopRoute(); yield break; }
            _owner.arrived = _owner.agent.isOnNavMesh && (!_owner.agent.hasPath || _owner.agent.remainingDistance <= _owner.agent.stoppingDistance + .1f);
            if (_owner.agent.isOnNavMesh) _owner.agent.ResetPath();
        }

        internal IEnumerator FollowWaypoints(System.Func<bool> stillValid, Vector3[] points)
        {
            _owner.crossing = true;
            try
            {
                foreach (var point in points)
                {
                    if (!stillValid()) yield break;
                    yield return Cross(point, stillValid);
                }
            }
            finally { _owner.crossing = false; }
        }

        internal IEnumerator Cross(Vector3 destination, System.Func<bool> stillValid = null)
        {
            _owner.look = destination - _owner.visual.position;
            while ((destination - _owner.visual.position).sqrMagnitude > .003f)
            {
                if (stillValid != null && !stillValid()) yield break;
                _owner.visual.position = Vector3.MoveTowards(_owner.visual.position, destination, _owner.Delta * _owner.agent.speed);
                yield return null;
            }
        }
    }
}
