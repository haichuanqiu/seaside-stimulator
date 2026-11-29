using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Yacht")]
    public sealed class YachtDefinition : BuildingDefinition
    {
        public override string NodeKind => YachtNode.Kind;
        public GameObject marinaPrefab,vesselPrefab;
    }
}
