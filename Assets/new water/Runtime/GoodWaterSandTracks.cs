using UnityEngine;

namespace GoodWater
{
    internal sealed class GoodWaterSandTracks
    {
        public float CarriedWater { get; private set; }
        float distanceSinceStep;

        public void Reset(float moisture = 0f)
        {
            CarriedWater = moisture;
            distanceSinceStep = 0f;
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
            if (!water || !walker.enabled || !walker.isGrounded || distance > 8f)
            {
                distanceSinceStep = 0f;
                return;
            }

            float spacing = Mathf.Max(0.1f, stepSpacing);
            for (float along = spacing - distanceSinceStep; along <= distance && distance > 0f; along += spacing)
            {
                Vector3 point = Vector3.Lerp(start, end, along / distance);
                if (!Physics.Raycast(point + Vector3.up * 0.25f, Vector3.down, out var hit, 0.5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                bool exposed = water.SampleHeight(hit.point) <= hit.point.y;
                if (water.WriteSandStep(hit, Mathf.Min(walker.bounds.extents.x, walker.bounds.extents.z),
                        imprintDepth, exposed ? CarriedWater : 0f) && exposed)
                    CarriedWater = Mathf.Max(0f, CarriedWater - waterPerStep);
            }
            distanceSinceStep = (distanceSinceStep + distance) % spacing;
        }
    }
}
