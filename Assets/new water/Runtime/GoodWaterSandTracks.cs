using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoodWater
{
    internal sealed class GoodWaterSandTracks
    {
        public float CarriedWater { get; private set; }
        float distanceSinceStep;
        float footSide = 1f;

        public void Reset(float moisture = 0f)
        {
            CarriedWater = moisture;
            distanceSinceStep = 0f;
            footSide = 1f;
        }

        public float UpdateMoisture(float depth, float dt)
        {
            float uptake = Mathf.Clamp01(depth / 0.10f);
            CarriedWater = uptake > 0f
                ? Mathf.MoveTowards(CarriedWater, 1f, 3f * uptake * dt)
                : Mathf.MoveTowards(CarriedWater, 0f, dt / 32f);
            return CarriedWater;
        }

        public void Record(GoodWaterSurface water, CharacterController walker, Vector3 start, Vector3 end,
            float stepSpacing = 0.72f, float imprintDepth = 0.065f, float waterPerStep = 0.13f)
        {
            float distance = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            if (!water || !walker.enabled || distance > 8f)
            {
                distanceSinceStep = 0f;
                return;
            }

            float spacing = Mathf.Max(0.1f, stepSpacing);
            var travel = new Vector2(end.x-start.x,end.z-start.z).normalized;
            var bounds = walker.bounds;
            float bodyRadius = Mathf.Min(bounds.extents.x,bounds.extents.z);
            float radius = Mathf.Clamp(bodyRadius*.57f,.13f,.18f);
            var soleOffset = new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)-walker.transform.position;
            // A grounded capsule can stand a little above its contact point on a slope.
            // In the air only accept contact within the controller's skin.
            float tolerance = walker.isGrounded ? bodyRadius : walker.skinWidth+.015f;
            float probeAbove = bodyRadius+.05f;
            var physics = walker.gameObject.scene.GetPhysicsScene();
            for (float along = spacing - distanceSinceStep; along <= distance && distance > 0f; along += spacing)
            {
                float side = footSide;
                footSide = -footSide;
                Vector3 lateral = new Vector3(travel.y,0,-travel.x);
                Vector3 point = Vector3.Lerp(start, end, along / distance) + soleOffset + lateral * (side*radius*.56f);
                if (!physics.Raycast(point + Vector3.up*probeAbove, Vector3.down, out var hit, probeAbove+tolerance,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < Mathf.Cos(walker.slopeLimit*Mathf.Deg2Rad)) continue;
                bool exposed = water.SampleHeight(hit.point) <= hit.point.y;
                if (water.WriteSandStep(hit, radius, imprintDepth, exposed ? CarriedWater : 0f, travel, side) && exposed)
                    CarriedWater = Mathf.Max(0f, CarriedWater - waterPerStep);
            }
            distanceSinceStep = (distanceSinceStep + distance) % spacing;
        }
    }
}
