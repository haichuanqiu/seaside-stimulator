using System.Collections.Generic;
using UnityEngine;
using CoralBayNext.Presentation;

namespace GoodWater
{
    // Each contact launches a damped surface wave packet. Successive packets from a
    // moving body interfere, so a wake keeps travelling after the body has passed.
    internal sealed class GoodWaterContacts
    {
        const int Capacity = 32;
        const float Lifetime = 3.4f;
        const float BobLifetime = 1.75f;
        readonly Vector4[] packets = new Vector4[Capacity];
        readonly float[] radii = new float[Capacity];
        // xy = wake direction. Gentle bobbing uses z for propagation speed, w for its envelope.
        readonly Vector4[] headings = new Vector4[Capacity];
        readonly float[] births = new float[Capacity];
        readonly Dictionary<Component, Contact> sources = new Dictionary<Component, Contact>();
        readonly List<Component> removed = new List<Component>();
        sealed class Contact
        {
            public Vector3 previous;
            public float travelled, lastStamp;
            public float previousSurface, swellTravel, quietSince, quietInterval;
            public float phase = -1;
            public bool canDrift;
            public bool initialized, wet;
            public CoralBayNext.Presentation.IslandWalkPlayer player;
        }
        int count;
        float discoverAt;
        public void Tick(GoodWaterSurface water)
        {
            float now = Time.time;
            for (int i = count - 1; i >= 0; i--)
            {
                float age = now - births[i];
                bool bob = headings[i].z > 0;
                if (age <= (bob ? BobLifetime : Lifetime))
                {
                    packets[i].z = age;
                    if (bob)
                        headings[i].w = Mathf.SmoothStep(0, 1, age / .24f)
                            * Mathf.SmoothStep(0, 1, (BobLifetime - age) / .85f);
                    continue;
                }
                --count;
                packets[i] = packets[count];
                births[i] = births[count];
                radii[i] = radii[count];
                headings[i] = headings[count];
            }
            if (now >= discoverAt)
            {
                discoverAt = now + 0.5f;
                foreach (var c in Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
                    Register(water, c);
                foreach (var prop in Object.FindObjectsByType<WalkFloatingProp>(FindObjectsSortMode.None))
                    if (prop.gameObject.scene == water.gameObject.scene && !sources.ContainsKey(prop))
                        sources.Add(prop,new Contact { canDrift=true });
                foreach (var rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
                {
                    if (rb.gameObject.scene != water.gameObject.scene) continue;
                    if (rb.GetComponentInParent<WalkFloatingProp>()) continue;
                    foreach (var c in rb.GetComponentsInChildren<Collider>())
                        if (c.attachedRigidbody == rb && !c.isTrigger) Register(water, c);
                }
            }
            var camera = Camera.main;
            foreach (var pair in sources)
            {
                var collider = pair.Key;
                var state = pair.Value;
                if (!collider || collider.gameObject.scene != water.gameObject.scene)
                {
                    removed.Add(collider);
                    continue;
                }
                Bounds bounds = default;
                bool active = collider is WalkFloatingProp prop
                    ? prop.TryGetSeaContact(out bounds)
                    : collider is Collider shape && shape.enabled && shape.gameObject.activeInHierarchy;
                if (!active)
                {
                    state.initialized = false;
                    state.quietInterval = 0;
                    state.travelled = 0;
                    continue;
                }
                if (collider is Collider physical) bounds = physical.bounds;
                var p = bounds.center;
                float surface = water.UndisturbedHeight(p);
                bool wet = bounds.min.y < surface && bounds.max.y > surface;
                var delta = p - state.previous;
                float step = new Vector2(delta.x, delta.z).magnitude;
                float radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z), 0.17f, 1.8f);
                if (state.initialized && delta.sqrMagnitude < 64f)
                {
                    bool plunge = state.previous.y - bounds.extents.y >= surface && bounds.max.y < surface;
                    state.travelled += wet ? step : 0;
                    bool entered = wet && !state.wet && (step > .008f || Mathf.Abs(delta.y) > .015f);
                    if ((entered && (!state.player || Mathf.Abs(delta.y)>step)) || plunge || (!state.player &&
                        wet && state.travelled >= Mathf.Max(0.32f, radius) && now - state.lastStamp >= 0.12f))
                    {
                        float speed = (step + Mathf.Abs(delta.y)) / Mathf.Max(Time.deltaTime, 0.001f);
                        float amplitude = Mathf.Clamp(0.045f + speed * 0.020f, 0.06f, 0.29f);
                        var hit = plunge ? Vector3.Lerp(state.previous, p, Mathf.InverseLerp(state.previous.y, p.y, surface)) : p;
                        var heading = !plunge && step > Mathf.Max(.001f,Mathf.Abs(delta.y))
                            ? new Vector2(delta.x,delta.z)/step : Vector2.zero;
                        Emit(hit, radius, amplitude, now, heading);
                        state.travelled = 0;
                        state.lastStamp = now;
                    }
                }
                bool still = step <= .08f * Time.deltaTime;
                bool resting = state.canDrift && wet && still && now - state.lastStamp > .8f
                    && camera && (p-camera.transform.position).sqrMagnitude < 35f*35f;
                if (resting) TickBobbing(state, p, radius, surface, now);
                else state.quietInterval = 0;
                if (!wet || delta.sqrMagnitude >= 64f || still || state.player)
                {
                    state.travelled = 0;
                }
                state.previous = p;
                state.wet = wet;
                state.initialized = true;
            }
            foreach (var c in removed) sources.Remove(c);
            removed.Clear();
        }

        void TickBobbing(Contact state, Vector3 p, float radius, float surface, float now)
        {
            // Accumulate the local swell, never the ripples we emit. On still water a
            // slower background rhythm keeps even an anchored float gently active.
            if (state.quietInterval == 0)
            {
                state.quietSince = now;
                state.swellTravel = 0;
                if (state.phase < 0) state.phase = Mathf.Repeat(p.x * .37f + p.z * .71f, 1f);
                state.quietInterval = 1.4f + 1.2f * state.phase;
            }
            else state.swellTravel += Mathf.Abs(surface - state.previousSurface);
            state.previousSurface = surface;

            float elapsed = now - state.quietSince;
            // A passing breaker should not pin every pulse to maximum strength.
            float swell = state.swellTravel / (.07f + state.swellTravel);
            float interval = Mathf.Max(1.35f, state.quietInterval * (1 - .48f * swell));
            if (elapsed < interval || count >= Capacity - 8) return;

            float size = Mathf.InverseLerp(.17f, 1.2f, radius);
            float strength = (.007f + .002f * state.phase + .005f * swell) * (1 + .28f * size);
            Emit(p, radius, strength, now, Vector2.zero, .70f + .22f * size + .12f * swell);
            state.quietSince = now;
            state.swellTravel = 0;
            // Golden-ratio spacing breaks lockstep without touching gameplay RNG.
            state.phase = Mathf.Repeat(state.phase + .618034f, 1f);
            state.quietInterval = 2.65f + 1.4f * state.phase;
        }

        void Register(GoodWaterSurface water, Collider c)
        {
            if (c.gameObject.scene == water.gameObject.scene && !sources.ContainsKey(c))
                sources.Add(c, new Contact { player = c.GetComponent<IslandWalkPlayer>(), canDrift = c.attachedRigidbody && !(c is CharacterController) });
        }

        void Emit(Vector3 p, float radius, float amplitude, float now, Vector2 heading, float bobSpeed = 0)
        {
            int index = count;
            if (count < Capacity) count++;
            else
            {
                index = 0;
                for (int i = 1; i < count; i++)
                    if (births[i] < births[index]) index = i;
            }
            packets[index] = new Vector4(p.x, p.z, 0, amplitude);
            births[index] = now;
            radii[index] = radius;
            headings[index] = new Vector4(heading.x, heading.y, bobSpeed, 0);
        }

        public void Bind(MaterialPropertyBlock block)
        {
            block.SetInt("_ContactCount", count);
            if (count == 0) return;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector2(packets[i].x, packets[i].y);
                float age = packets[i].z;
                var extent = Vector2.one * (headings[i].z > 0
                    ? BobFront(radii[i], headings[i].z, age) + 3 * BobWidth(radii[i], age)
                    : (1.02f + 1.91f*radii[i] + 2.06f*age)*1.34f);
                min = Vector2.Min(min, p-extent);
                max = Vector2.Max(max, p+extent);
            }
            block.SetVector("_ContactBounds", new Vector4(min.x, min.y, max.x, max.y));
            block.SetVectorArray("_ContactPackets", packets);
            block.SetFloatArray("_ContactRadii", radii);
            block.SetVectorArray("_ContactHeadings", headings);
        }

        // Keep water-height queries in step with ContactArrival in GoodWaterWaves.hlsl.
        static float Arrival(float distance, float sourceRadius, float speed, float age)
        {
            float localAge = age - Mathf.Max(0, distance - sourceRadius) / speed;
            return Mathf.SmoothStep(0, 1, localAge / .18f);
        }

        static float BobFront(float radius, float speed, float age) => radius * .88f + speed * age;
        static float BobWidth(float radius, float age) => .17f + .09f * radius + .055f * age;

        public float Height(Vector2 p)
        {
            float height = 0;
            for (int i = 0; i < count; i++)
            {
                var packet = packets[i];
                float age = packet.z, radius = radii[i];
                Vector2 delta = p - new Vector2(packet.x, packet.y);
                float along = Vector2.Dot(delta,new Vector2(headings[i].x,headings[i].y));
                float rear = Mathf.Min(0,along);
                float distance = Mathf.Sqrt(Mathf.Max(0,delta.sqrMagnitude-.44f*rear*rear));
                float angle = along/Mathf.Max(.001f,delta.magnitude);
                float wing = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.82f,Mathf.Abs(angle+.37f)));
                bool bob = headings[i].z > 0;
                bool radial = headings[i].x == 0 && headings[i].y == 0;
                float weight = radial ? 1 : wing;
                float width = bob ? BobWidth(radius, age) : 0.34f + radius * 0.42f + age * 0.12f;
                float front = bob ? BobFront(radius, headings[i].z, age) : radius * .65f + age * 1.7f;
                float u = (distance - front) / width;
                if (Mathf.Abs(u) > 3) continue;
                float arrival = bob ? headings[i].w : Arrival(distance, radius*.65f, 2.05f, age);
                // The same signed crest/trough profile as GoodWaterWaves.ContactWave.
                float phase = u * (u > 0 ? 1.42f : .82f);
                float profile = radial
                    ? .88f * Mathf.Exp(-.60f*phase*phase - age*.72f) * Mathf.Cos(3.2f*phase)
                    : .28f * Mathf.Exp(-.48f*u*u - age*.95f);
                height += arrival * profile * packet.w * weight * Mathf.Clamp01((Lifetime-age)*3)
                    * (1-Mathf.SmoothStep(0,1,Mathf.Abs(u)-2));
            }
            return height;
        }
    }
}
