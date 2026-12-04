using System.Collections.Generic;
using UnityEngine;

namespace GoodWater
{
    // Each contact launches a damped surface wave packet. Successive packets from a
    // moving body interfere, so a wake keeps travelling after the body has passed.
    internal sealed class GoodWaterContacts
    {
        const int Capacity = 32;
        const float Lifetime = 3.4f;
        readonly Vector4[] packets = new Vector4[Capacity];
        readonly float[] radii = new float[Capacity];
        readonly Vector4[] headings = new Vector4[Capacity];
        readonly float[] births = new float[Capacity];
        readonly Dictionary<Collider, Contact> sources = new Dictionary<Collider, Contact>();
        readonly List<Collider> removed = new List<Collider>();
        sealed class Contact
        {
            public Vector3 previous;
            public float travelled, lastStamp;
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
                if (now - births[i] <= Lifetime)
                {
                    float age = now - births[i];
                    packets[i].z = age;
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
                foreach (var rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None))
                {
                    if (rb.gameObject.scene != water.gameObject.scene) continue;
                    foreach (var c in rb.GetComponentsInChildren<Collider>())
                        if (c.attachedRigidbody == rb && !c.isTrigger) Register(water, c);
                }
            }
            foreach (var pair in sources)
            {
                var collider = pair.Key;
                var state = pair.Value;
                if (!collider || collider.gameObject.scene != water.gameObject.scene)
                {
                    removed.Add(collider);
                    continue;
                }
                if (!collider.enabled || !collider.gameObject.activeInHierarchy)
                {
                    state.initialized = false;
                    state.travelled = 0;
                    continue;
                }
                var bounds = collider.bounds;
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
                if (!wet || delta.sqrMagnitude >= 64f || step <= .08f*Time.deltaTime || state.player)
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

        void Register(GoodWaterSurface water, Collider c)
        {
            if (c.gameObject.scene == water.gameObject.scene && !sources.ContainsKey(c))
                sources.Add(c, new Contact { player = c.GetComponent<CoralBayNext.Presentation.IslandWalkPlayer>() });
        }

        void Emit(Vector3 p, float radius, float amplitude, float now, Vector2 heading)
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
            headings[index] = new Vector4(heading.x,heading.y,0,0);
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
                var extent = Vector2.one * (1.02f + 1.91f*radii[i] + 2.06f*age)*1.34f;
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
                float weight = Mathf.Lerp(1,wing,headings[i].sqrMagnitude);
                float width = 0.34f + radius * 0.42f + age * 0.12f;
                float u = (distance - radius * 0.65f - age * 1.7f) / width;
                if (Mathf.Abs(u) > 3) continue;
                float impactArrival = Arrival(distance, radius*.65f, 2.05f, age);
                height += impactArrival * .28f * packet.w * weight * Mathf.Exp(-.48f*u*u - age*.95f)
                    * Mathf.Clamp01((Lifetime-age)*3)
                    * (1-Mathf.SmoothStep(0,1,Mathf.Abs(u)-2));
            }
            return height;
        }
    }
}
