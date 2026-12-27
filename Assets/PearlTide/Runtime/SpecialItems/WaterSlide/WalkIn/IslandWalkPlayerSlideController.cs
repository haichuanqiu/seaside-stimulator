using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class IslandWalkPlayerSlideController
    {
        readonly IslandWalkPlayer _owner;
        internal IslandWalkPlayerSlideController(IslandWalkPlayer _owner) => this._owner = _owner;

float slideCooldown;

        float rideDistance;
        internal void TrackSlideEntrance(Collider other)
        {
            var candidate = other.GetComponentInParent<WalkSlide>();
            if (candidate && candidate.IsEntrance(other)) _owner.nearbySlideEntrance = other;
        }

        void TryStartSlide(Collider other)
        {
            if (!_owner.isActiveAndEnabled || IslandWalkPlayer.Active != _owner || !_owner.body || !_owner.body.enabled || _owner.Paused || _owner.MenuOpen ||
                _owner.seat || _owner.slide || Time.time < slideCooldown) return;
            var candidate = other.GetComponentInParent<WalkSlide>();
            var feet = _owner.body.bounds.center - Vector3.up * _owner.body.bounds.extents.y;
            if (!candidate || !candidate.AtEntrance(other, feet) || !candidate.Begin(_owner, feet)) return;
            _owner.nearbySlideEntrance = null;
            _owner.slide = candidate;
            rideDistance = _owner.vertical = 0;
            _owner.Deck.Release();
            _owner.ExitWater();
            _owner.body.enabled = false;
            _owner.transform.position = _owner.slide.PositionFor(_owner);
            var direction = _owner.slide.DirectionFor(_owner);
            _owner.yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _owner.pitch = 18;
            _owner.NotifySlideStarted();
        }

        internal bool UpdateSlide(float dt)
        {
            if (IslandWalkPlayer.ReferenceEquals(_owner.slide, null) && _owner.nearbySlideEntrance) TryStartSlide(_owner.nearbySlideEntrance);
            if (IslandWalkPlayer.ReferenceEquals(_owner.slide, null)) return false;
            if (_owner.slide && _owner.slide.UsedBy(_owner))
            {
                AdvanceSlide(dt);
                return true;
            }
            _owner.slide = null;
            _owner.body.enabled = true;
            _owner.vertical = 0;
            return false;
        }

        internal void ReleaseSlide()
        {
            if (_owner.slide) _owner.slide.Release(_owner);
            _owner.slide = null;
            rideDistance = 0;
        }

        void AdvanceSlide(float dt)
        {
            bool complete = _owner.slide.Step(_owner, Vector3.zero, dt);
            var previous = _owner.transform.position;
            _owner.transform.position = _owner.slide.PositionFor(_owner);
            rideDistance += Vector3.Distance(previous,_owner.transform.position);
            _owner.ReportSlide(rideDistance);
            if (!complete) return;
            _owner.slide.Release(_owner);
            var finished=_owner.slide;
            var direction=_owner.slide.Tangent(1);direction.y=0;_owner.transform.position+=direction.normalized*.65f;
            _owner.slide=null;_owner.body.enabled=true;_owner.vertical=-2;slideCooldown=Time.time+1.5f;
            _owner.FinishSlide(finished,rideDistance);
        }
    }
}
