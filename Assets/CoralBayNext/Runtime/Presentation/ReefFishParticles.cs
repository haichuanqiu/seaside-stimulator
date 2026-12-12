using UnityEngine;

namespace CoralBayNext.Presentation
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(ParticleSystem))]
    public sealed class ReefFishParticles : MonoBehaviour
    {
        public enum Swim { Cruise, Circle, Dart, Graze }
        public Swim swim;
        public int seed, count;
        public float radius, verticalRange, length;
        public Color32 primary, accent;

        struct Individual
        {
            public float phase, lane, height, gait;
        }
        ParticleSystem particles;
        ParticleSystemRenderer display;
        Individual[] members;
        ParticleSystem.Particle[] buffer;
        float nextFrame;
        static int cameraFrame = -1;
        static Camera view;
        static IslandWalkPlayer diver;
        static float nextSearch;
        static Vector3 eye, playerPosition;

        // Zero means render cadence. Measure the closest part of the school, not its pivot.
        float AnimationRate()
        {
            if (!Application.isPlaying) return 30f;
            if (cameraFrame != Time.frameCount)
            {
                cameraFrame = Time.frameCount;
                view = Camera.main;
                if (!diver && Time.unscaledTime >= nextSearch)
                {
                    diver = FindFirstObjectByType<IslandWalkPlayer>();
                    nextSearch = Time.unscaledTime + 1;
                }
                if (view) eye = view.transform.position;
                playerPosition = diver && diver.isActiveAndEnabled ? diver.transform.position : eye;
            }
            var bounds = display.bounds;
            float d2 = Mathf.Min(bounds.SqrDistance(playerPosition),bounds.SqrDistance(eye));
            return d2 < 20*20 ? 0 : d2 < 36*36 ? 45 : d2 < 56*56 ? 30 : 15;
        }

        void OnEnable()
        {
            particles = GetComponent<ParticleSystem>();
            display = GetComponent<ParticleSystemRenderer>();
            if (count < 1 || radius <= 0) return;
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.Play(false);
            particles.Pause(false);
            display.localBounds = new Bounds(Vector3.zero, 2 * new Vector3(radius + length, verticalRange + length, radius + length));
            var random = new System.Random(seed);
            float Sample() => (float)random.NextDouble();
            members = new Individual[count];
            buffer = new ParticleSystem.Particle[count];
            for (int i = 0; i < count; i++)
            {
                members[i] = new Individual { phase = Sample() * 6.2832f, lane = Sample(), height = Sample()*2-1, gait = Sample() };
                buffer[i].startSize = length * Mathf.Lerp(.72f, 1.18f, Sample());
                buffer[i].startColor = Color32.Lerp(primary, accent, Mathf.Pow(Sample(), 1.7f));
                var tint = buffer[i].startColor;
                tint.a = (byte)(members[i].phase*40.58f);
                buffer[i].startColor = tint;
                buffer[i].randomSeed = (uint)random.Next(1,int.MaxValue);
                buffer[i].remainingLifetime = buffer[i].startLifetime = 100000f;
            }
            Draw(Clock());
        }

        float Clock() => (Application.isPlaying ? Time.time : Time.realtimeSinceStartup) + seed % 317;

        Vector3 Position(Individual f, float time)
        {
            float t, x, y, z;
            switch (swim)
            {
                case Swim.Cruise: // A ribbon with the rear fish following the leaders through bends.
                    t = time * .98f / radius + f.phase * .31f;
                    x = (.66f+.17f*f.lane)*Mathf.Sin(t);
                    z = (.43f+.12f*f.height)*Mathf.Sin(2*t)+.12f*(f.lane-.5f);
                    y = f.height*.46f+.32f*Mathf.Sin(t*2+f.lane);
                    break;
                case Swim.Circle:
                    t = time*(.73f+.18f*f.gait)/radius+f.phase;
                    x = (.45f+.39f*f.lane)*Mathf.Cos(t);
                    z = (.44f+.30f*f.lane)*Mathf.Sin(t);
                    y = .44f*f.height+.33f*Mathf.Sin(t*2+f.phase);
                    break;
                case Swim.Dart: // A smooth burst of speed followed by a near stop.
                    float pulse = time*(.79f+.13f*f.gait)+f.phase*.40f;
                    t = .72f*(pulse-.90f*Mathf.Sin(pulse))/radius+f.phase*.37f;
                    x = .70f*Mathf.Sin(2*t)+.10f*f.height;
                    z = (.42f+.20f*f.lane)*Mathf.Cos(t);
                    y = .42f*f.height+.35f*Mathf.Sin(t*3+f.gait);
                    break;
                default: // Small, individual grazing loops with repeated dips toward the reef.
                    t = time*(.38f+.18f*f.gait)+f.phase;
                    x = .53f*Mathf.Sin(f.phase)+.22f*Mathf.Sin(t);
                    z = .50f*Mathf.Cos(f.phase)+.23f*Mathf.Sin(2*t);
                    y = .24f*f.height-.48f*Mathf.Cos(2*t)+.12f*Mathf.Sin(t);
                    break;
            }
            return new Vector3(x*radius,y*verticalRange,z*radius);
        }

        void Draw(float time)
        {
            for (int i = 0; i < members.Length; i++)
            {
                var fish = members[i];
                Vector3 p = Position(fish,time);
                Vector3 heading = Position(fish,time+.052f)-p;
                buffer[i].position = p;
                if (heading.sqrMagnitude > 1e-10f)
                    buffer[i].rotation3D = Quaternion.LookRotation(heading).eulerAngles;
            }
            particles.SetParticles(buffer, buffer.Length);
        }

        void LateUpdate()
        {
            if (members == null || !display.isVisible) return;
            float now = Clock();
            float rate = AnimationRate();
            if (rate == 0)
            {
                nextFrame = 0;
                Draw(now);
                return;
            }
            if (now < nextFrame) return;
            // Offset the sampling grid per school so distant fish don't all update on one frame.
            float phase = (seed & 1023) / 1024f;
            nextFrame = (Mathf.Floor(now * rate + phase) + 1f - phase) / rate;
            Draw(now);
        }

        void OnDisable()
        {
            if (particles) particles.Clear(false);
            members = null;
            nextFrame = 0;
        }
    }
}
