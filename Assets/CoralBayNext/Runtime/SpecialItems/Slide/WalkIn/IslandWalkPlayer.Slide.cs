using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandWalkPlayer
    {
        WalkSlide slide;float slideCooldown;

        public event System.Action SlideStarted;
        public event System.Action<WalkSlide,float> SlideEnded;
        public event System.Action<float> SlideProgress;

        float rideDistance;

        Collider nearbySlideEntrance;

        void OnTriggerEnter(Collider other) => TrackSlideEntrance(other);
        void OnTriggerStay(Collider other) => TrackSlideEntrance(other);
        void OnTriggerExit(Collider other)
        {
            if (nearbySlideEntrance == other) nearbySlideEntrance = null;
        }
        void TrackSlideEntrance(Collider other)
        {
            var candidate = other.GetComponentInParent<WalkSlide>();
            if (candidate && candidate.IsEntrance(other)) nearbySlideEntrance = other;
        }

        void TryStartSlide(Collider other)
        {
            if (!isActiveAndEnabled || Active != this || !body || !body.enabled || Paused || MenuOpen ||
                seat || slide || Time.time < slideCooldown) return;
            var candidate = other.GetComponentInParent<WalkSlide>();
            var feet = body.bounds.center - Vector3.up * body.bounds.extents.y;
            if (!candidate || !candidate.AtEntrance(other, feet) || !candidate.Begin(this, feet)) return;
            nearbySlideEntrance = null;
            slide = candidate;
            rideDistance = vertical = 0;
            movingVessel = null;
            ExitWater();
            body.enabled = false;
            transform.position = slide.PositionFor(this);
            var direction = slide.DirectionFor(this);
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            pitch = 18;
            SlideStarted?.Invoke();
        }

        bool UpdateSlide(float dt)
        {
            if (ReferenceEquals(slide, null) && nearbySlideEntrance) TryStartSlide(nearbySlideEntrance);
            if (ReferenceEquals(slide, null)) return false;
            if (slide && slide.UsedBy(this))
            {
                AdvanceSlide(dt);
                return true;
            }
            slide = null;
            body.enabled = true;
            vertical = 0;
            return false;
        }

        void ReleaseSlide()
        {
            if (slide) slide.Release(this);
            slide = null;
            rideDistance = 0;
        }

        void AdvanceSlide(float dt)
        {
            bool complete = slide.Step(this, Vector3.zero, dt);
            var previous = transform.position;
            transform.position = slide.PositionFor(this);
            rideDistance += Vector3.Distance(previous,transform.position);
            SlideProgress?.Invoke(rideDistance);
            if (!complete) return;
            slide.Release(this);
            var finished=slide;
            var direction=slide.Tangent(1);direction.y=0;transform.position+=direction.normalized*.65f;
            slide=null;body.enabled=true;vertical=-2;slideCooldown=Time.time+1.5f;
            SlideEnded?.Invoke(finished,rideDistance);
        }
    }
}
