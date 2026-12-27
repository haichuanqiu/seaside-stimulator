using UnityEngine;

namespace PearlTide.Presentation
{
    // Only the editor needs to know the stock. The swimming component works
    // equally well on an authored GameObject without a building document.
    public interface IShoalStock
    {
        int SchoolCapacity(int species);
    }

    [CreateAssetMenu(menuName="Pearl Tide/Fish school")]
    public sealed class ShoalDefinition : BuildingItemDefinition
    {
        [Range(0,2)] public int species;
        public override bool AllowsWaterPlacement=>true;
        public override bool CanReplaceWith(BuildingDefinition other)=>false;
    }
}
