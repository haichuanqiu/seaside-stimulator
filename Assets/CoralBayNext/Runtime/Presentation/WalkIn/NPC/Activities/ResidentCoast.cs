using System.Collections;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [DisallowMultipleComponent]
    public sealed class ResidentCoast : ResidentActivity
    {
        Vector3 seaDirection;
        WalkMotion? shorePose;
        protected override bool UsesAttractionAreas => false;
        public override float AttractionForAge(ResidentAge age) => 2f * base.AttractionForAge(age);

        protected override bool Plan(IslandResident actor)
        {
            float start = Random.value * 360;
            bool seekWater = Random.value < .7f;
            float sea = actor.island.sea;
            for (int i = 0; i < 8; i++)
            {
                var direction = Quaternion.Euler(0, start + i * 45, 0) * Vector3.forward;
                var shore = actor.transform.position;
                for (int j = 1; j <= 7; j++)
                {
                    var probe = actor.transform.position + direction * (j * 3);
                    probe.y = sea;
                    if (!IslandResidents.Sample(probe, 2.2f, out var p)) continue;
                    if (p.y > sea - .18f) { shore = p; continue; }
                    if (seekWater && p.y > sea - WalkWater.SwimEntryDepth && j < 7) continue;
                    if (!actor.Route(seekWater ? p : shore)) break;
                    seaDirection = direction;
                    return true;
                }
            }
            return false;
        }

        public override IEnumerator Use(IslandResident actor)
        {
            yield return actor.Travel(() => actor.Doing(this));
            if (!actor.Doing(this) || !actor.arrived) yield break;
            actor.look = seaDirection;
            if (actor.Swimming)
            {
                yield return actor.Rest(Random.Range(1f, 2.5f));
                if (!actor.Doing(this)) yield break;
                var target = actor.transform.position + Vector3.Cross(Vector3.up, seaDirection) * Random.Range(3f, 7f);
                if (IslandResidents.Sample(target, 1.2f, out var p) && p.y < actor.island.sea - WalkWater.SwimEntryDepth && actor.Route(p))
                    yield return actor.Travel(() => actor.Doing(this));
            }
            if (!actor.Doing(this)) yield break;
            shorePose = actor.InWater ? WalkMotion.Splash : WalkMotion.Watch;
            yield return actor.Rest(Random.Range(4f, 9f));
        }

        internal override ResidentActivityPose PoseFor(IslandResident actor, bool stationary) =>
            new ResidentActivityPose { motion = shorePose };

        public override void Cancel(IslandResident actor)
        {
            shorePose = null;
            if (actor.agent.isOnNavMesh) actor.agent.ResetPath();
        }
    }
}
