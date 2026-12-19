using UnityEngine;

namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Curtain Fixture")]
    public sealed class CurtainFixtureDefinition : BuildingItemDefinition
    {
        public BuildingItemDefinition pairedWindow,pairedCurtain;
        [Tooltip("Local rail center for a fitted curtain, measured from this prefab's origin.")]
        public Vector3 curtainRailCenter;
        [Min(0)] public float curtainRailWidth;
        [Tooltip("Vertical distance from the rail center to the curtain hem."), Min(0)]
        public float curtainDrop;
    }
}
