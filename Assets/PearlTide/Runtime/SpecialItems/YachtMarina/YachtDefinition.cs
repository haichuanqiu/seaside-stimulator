using PearlTide.Model.Buildings;
using UnityEngine;
namespace PearlTide.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Yacht")]
    public sealed class YachtDefinition : BuildingDefinition
    {
        public override string NodeKind => YachtNode.Kind;
        public GameObject marinaPrefab,vesselPrefab;
    }
}
