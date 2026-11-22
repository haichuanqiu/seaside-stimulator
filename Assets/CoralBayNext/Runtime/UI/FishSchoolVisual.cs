using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DisallowMultipleComponent, RequireComponent(typeof(ParticleSystem))]
    public sealed class FishSchoolVisual : MonoBehaviour
    {
        public enum MovementMode
        {
            [InspectorName("同向群游 / School Together")] SchoolTogether,
            [InspectorName("分组绕游 / Orbit Groups")] OrbitGroups
        }
        public MovementMode movementMode = MovementMode.SchoolTogether;
        [Range(0, 256)] public int count = 24;
        [Min(.1f)] public float radius = 8f;
        [Min(0f)] public float verticalRange = .65f;
        [Min(0f)] public float swimSpeed = 1.7f;
        [Range(0f, .6f)] public float speedVariation = .32f;
        [Tooltip("Mean spacing within the synchronized school.")]
        [Range(.25f, 1.5f)] public float meanSpacing = 1f;
        [Range(0f, .5f)] public float spacingVariation = .3f;
        [Tooltip("Local yaw that points the mesh nose along +Z.")]
        public float meshYaw = 90f;

        ParticleSystem school;
        ParticleSystem.Particle[] fish;
        float distance;
        float elapsed;
        float schoolPhase;

        // Smooth signed random targets, with a matching slope for fish pitch and heading.
        float Variation(float phase, int channel, out float slope)
        {
            int index = Mathf.FloorToInt(phase);
            float t = phase - index;
            float a = Target(index, channel);
            float delta = Target(index + 1, channel) - a;
            slope = 6f * t * (1f - t) * delta;
            return a + t * t * (3f - 2f * t) * delta;
        }

        float Target(int index, int channel)
        {
            unchecked
            {
                uint x = (uint)(routeSeed ^ index * 73856093 ^ channel * 19349663);
                x ^= x >> 16;
                x *= 0x7feb352du;
                x ^= x >> 15;
                x *= 0x846ca68bu;
                x ^= x >> 16;
                return (x & 65535u) / 32767.5f - 1f;
            }
        }

        readonly Vector3[] knots = new Vector3[6];
        int cachedSegment = int.MinValue;
        int routeSeed;

        Vector3 RouteKnot(int index)
        {
            var random = new System.Random(unchecked(routeSeed + index * 73856093));
            float angle = (float)random.NextDouble() * Mathf.PI * 2;
            float reach = .52f + .28f * (float)random.NextDouble();
            return new Vector3(reach*Mathf.Cos(angle), (float)random.NextDouble()*.7f-.35f,
                reach*Mathf.Sin(angle));
        }

        void Awake()
        {
            routeSeed = transform.position.GetHashCode();
            schoolPhase = 2f + Target(0, 4);
            school = GetComponent<ParticleSystem>();
            school.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = school.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 256;
            main.startRotation3D = true;
            var emission = school.emission;
            emission.enabled = false;
        }

        void OnEnable() => Draw();

        void Update()
        {
            elapsed += Time.deltaTime;
            float pace = Variation(elapsed * .33f + schoolPhase, 1, out _);
            distance += Time.deltaTime * swimSpeed * (1f + speedVariation * pace);
            Draw();
        }

        void Draw()
        {
            int total = Mathf.Clamp(count, 0, 256);
            if (fish == null || fish.Length != total) fish = new ParticleSystem.Particle[total];
            float range = Mathf.Max(.1f, radius);
            float phase = distance / (range * .55f);
            bool together = movementMode == MovementMode.SchoolTogether;
            float routeTime = distance / (range * .72f);
            int segment = Mathf.FloorToInt(routeTime);
            if (together && segment != cachedSegment)
            {
                cachedSegment = segment;
                for (int k = 0; k < knots.Length; k++)
                    knots[k] = RouteKnot(segment + k - 2);
            }
            float spreadNoise = Variation(distance * .15f + schoolPhase, 2, out float spreadSlope);
            float spread = meanSpacing * (1f + spacingVariation * spreadNoise);
            float spreadRate = meanSpacing * spacingVariation * spreadSlope * .15f;
            float dive = Variation(distance * .27f + schoolPhase, 3, out float diveSlope);
            for (int i = 0; i < total; i++)
            {
                // Small shoals share a heading; individual spacing and tail beats differ.
                float seed = i * 2.399963f;
                float lane = Mathf.Repeat(i * .618034f + .37f, 1f);
                Quaternion heading;
                if (together)
                {
                    // Leaders enter each bend first. Followers trace the same bend later.
                    float cruise = distance * .62f + seed;
                    float t = routeTime - .42f * lane + .025f * Mathf.Sin(cruise) / Mathf.Max(1f,range);
                    int part = Mathf.FloorToInt(t);
                    float u = t - part, v = 1f-u;
                    int k = part - segment + 1;
                    Vector3 a = knots[k], b = knots[k+1], c = knots[k+2], d = knots[k+3];
                    Vector3 path = (v*v*v*a + (4-6*u*u+3*u*u*u)*b
                        + (1+3*u+3*u*u-3*u*u*u)*c + u*u*u*d) / 6f;
                    Vector3 velocity = .5f*v*v*(b-a) + (.5f+u*v)*(c-b) + .5f*u*u*(d-c);
                    var scale = new Vector3(range,verticalRange,range);
                    Vector3 offset = new Vector3(.12f*Mathf.Sin(seed),.48f*Mathf.Cos(seed),
                        .09f*Mathf.Sin(seed*2.17f));
                    float sway = .018f*Mathf.Sin(cruise);
                    offset.x += sway;
                    offset.y = .16f*Mathf.Cos(seed) + .13f*Mathf.Sin(cruise*.78f);
                    fish[i].position = Vector3.Scale(path + offset * spread + Vector3.up * (.43f * dive), scale);
                    velocity = Vector3.Scale(velocity,scale) * (1f/(range*.72f)
                        + .0155f*Mathf.Cos(cruise)/Mathf.Max(1f,range));
                    velocity += Vector3.Scale(offset, scale) * spreadRate;
                    velocity.x += range * spread * .01116f * Mathf.Cos(cruise);
                    velocity.y += verticalRange * (spread * .06287f * Mathf.Cos(cruise*.78f) + .43f * .27f * diveSlope);
                    heading = velocity.sqrMagnitude > .000001f ? Quaternion.LookRotation(velocity) : Quaternion.identity;
                }
                else
                {
                    float a = phase + (i % 3) * 2.094395f + .55f * Mathf.Sin(seed);
                    float rx = range * (.39f + .57f * lane);
                    float rz = range * (.32f + .44f * lane);
                    float bob = a * 2f + seed;
                    var tangent = new Vector3(-rx * Mathf.Sin(a), .48f * verticalRange * Mathf.Cos(bob), rz * Mathf.Cos(a));
                    fish[i].position = new Vector3(rx * Mathf.Cos(a),
                        verticalRange * (.7f * Mathf.Sin(seed) + .24f * Mathf.Sin(bob)), rz * Mathf.Sin(a));
                    heading = Quaternion.LookRotation(tangent);
                }
                fish[i].rotation3D = (heading * Quaternion.Euler(0, meshYaw + 4 * Mathf.Sin(distance * 5 + seed), 0)).eulerAngles;
                fish[i].startSize = .68f + .38f * lane;
                fish[i].startColor = Color.white;
                fish[i].remainingLifetime = fish[i].startLifetime = 10000;
            }
            school.SetParticles(fish, total);
        }

        void OnDisable() { if (school) school.Clear(); }
    }
}
