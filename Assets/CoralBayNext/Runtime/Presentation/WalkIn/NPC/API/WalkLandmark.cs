using UnityEngine;
using System.Collections.Generic;

namespace CoralBayNext.Presentation
{
    public sealed class WalkLandmark : ResidentAttraction, ITaggedSource
    {
        public const string Residence = "residence", Destination = "destination";
        internal const string Boardwalk = "boardwalk";
        static readonly List<WalkLandmark> enabledMarks = new();
        internal static IReadOnlyList<WalkLandmark> Enabled => enabledMarks;
        void OnEnable() => enabledMarks.Add(this);
        void OnDisable() => enabledMarks.Remove(this);
        internal bool Matches(Transform root, string role) => HasTag(role) && transform.IsChildOf(root);

        public string landmarkTag = Residence;
        public string householdId;
        public Vector3 localPoint;
        [Min(0)] public float attraction = 4f;
        public override float AttractionForAge(ResidentAge age) => attraction * base.AttractionForAge(age);
        [Min(2)] public float visitRadius = 7f;
        [Tooltip("Optional local-space scenic trail. Residents visit different sections of the trail.")]
        public Vector3[] scenicTrail;
        internal Vector3 VisitCenter()
        {
            if (scenicTrail == null || scenicTrail.Length < 2) return Point;
            int segment = Random.Range(1, scenicTrail.Length);
            return transform.TransformPoint(Vector3.Lerp(scenicTrail[segment-1], scenicTrail[segment], Random.value));
        }
        public bool HasTag(string tag) => landmarkTag == tag;
        public Vector3 Point => transform.TransformPoint(localPoint);
    }
}
