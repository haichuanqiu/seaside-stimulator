using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Island Catalog")]
    public sealed class ArrivalIslandCatalog : ScriptableObject
    {
        public ArrivalIslandDefinition startingIsland;
        public List<ArrivalIslandDefinition> islands = new List<ArrivalIslandDefinition>();
    }
}
