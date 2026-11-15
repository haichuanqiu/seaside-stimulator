using System.Collections.Generic;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [CreateAssetMenu(menuName="Coral Bay Next/Island Catalog")]
    public sealed class ArrivalIslandCatalog : ScriptableObject
    {
        public List<ArrivalIslandDefinition> islands = new List<ArrivalIslandDefinition>();
    }
}
