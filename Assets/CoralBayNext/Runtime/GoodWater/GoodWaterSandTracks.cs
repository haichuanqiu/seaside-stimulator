using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodWater
{
    internal sealed class GoodWaterSandTracks
    {
        public float CarriedWater { get; private set; }
        float distanceSinceStep;
        float footSide = 1f;
        bool wasOnFoot = true;

        public void Reset(float moisture = 0f)
        {
            CarriedWater = moisture;
            distanceSinceStep = 0f;
            footSide = 1f;
            wasOnFoot = true;
        }

        public float UpdateMoisture(float depth, float dt)
        {
            float uptake = Mathf.Clamp01(depth / 0.10f);
            CarriedWater = uptake > 0f
                ? Mathf.MoveTowards(CarriedWater, 1f, 3f * uptake * dt)
                : Mathf.MoveTowards(CarriedWater, 0f, dt / 32f);
            return CarriedWater;
        }

        public void Record(GoodWaterSurface water, CharacterController walker, Vector3 start, Vector3 end, bool onFoot,
            float stepSpacing = 0.72f, float imprintDepth = 0.065f, float waterPerStep = 0.13f)
        {
            onFoot &= walker.enabled;
            bool walkedSegment = wasOnFoot && onFoot;
            wasOnFoot = onFoot;
            if (!walkedSegment)
            {
                distanceSinceStep = 0f;
                return;
            }

            var bounds = walker.bounds;
            float bodyRadius = Mathf.Min(bounds.extents.x,bounds.extents.z);
            var soleOffset = new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)-walker.transform.position;
            // A grounded capsule can stand a little above its contact point on a slope.
            // In the air only accept contact within the controller's skin.
            float tolerance = walker.isGrounded ? bodyRadius : walker.skinWidth+.015f;
            StampTrail(water,walker.gameObject.scene.GetPhysicsScene(),start+soleOffset,end+soleOffset,bodyRadius,
                tolerance,Mathf.Cos(walker.slopeLimit*Mathf.Deg2Rad),stepSpacing,imprintDepth,waterPerStep);
        }

        internal sealed class Resident : CoralBayNext.Presentation.ISandWalkerTracks
        {
            readonly GoodWaterSandTracks tracks = new GoodWaterSandTracks();
            readonly GoodWaterSurface water;
            readonly PhysicsScene physics;
            readonly float radius;
            Vector3 previous;
            bool wasWalking;

            internal Resident(GoodWaterSurface water, PhysicsScene physics, float radius)
            {
                this.water = water;
                this.physics = physics;
                this.radius = radius;
            }

            public void Tick(Vector3 feet, bool walking, float waterDepth, float dt)
            {
                tracks.UpdateMoisture(waterDepth,dt);
                if (walking && wasWalking)
                    tracks.StampTrail(water,physics,previous,feet,radius,radius,.65f,.72f,.065f,.13f);
                else tracks.distanceSinceStep = 0f;
                previous = feet;
                wasWalking = walking;
            }
        }

        void StampTrail(GoodWaterSurface water, PhysicsScene physics, Vector3 start, Vector3 end,
            float bodyRadius, float tolerance, float minNormalY, float stepSpacing, float imprintDepth, float waterPerStep)
        {
            var travel = new Vector2(end.x-start.x,end.z-start.z);
            float distance = travel.magnitude;
            if (!water || distance > 8f) { distanceSinceStep = 0f; return; }
            if (distance <= 0f) return;
            travel /= distance;
            float spacing = Mathf.Max(.1f,stepSpacing);
            float radius = Mathf.Clamp(bodyRadius*.57f,.13f,.18f);
            float probeAbove = bodyRadius+.05f;
            for (float along = spacing - distanceSinceStep; along <= distance && distance > 0f; along += spacing)
            {
                float side = footSide;
                footSide = -footSide;
                Vector3 lateral = new Vector3(travel.y,0,-travel.x);
                Vector3 point = Vector3.Lerp(start, end, along / distance) + lateral * (side*radius*.56f);
                if (!physics.Raycast(point + Vector3.up*probeAbove, Vector3.down, out var hit, probeAbove+tolerance,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < minNormalY) continue;
                bool exposed = water.SampleHeight(hit.point) <= hit.point.y;
                if (water.WriteSandStep(hit, radius, imprintDepth, exposed ? CarriedWater : 0f, travel, side) && exposed)
                    CarriedWater = Mathf.Max(0f, CarriedWater - waterPerStep);
            }
            distanceSinceStep = (distanceSinceStep + distance) % spacing;
        }
    }
}
