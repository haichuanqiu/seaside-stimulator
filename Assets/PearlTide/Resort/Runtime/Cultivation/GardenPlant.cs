using UnityEngine;

namespace PearlResort
{
    public interface ICrop
    {
        Kind Kind { get; }
        int Growth { get; set; }
        bool Wet { get; set; }
        bool Harvested { get; set; }
    }

    // Only food and flower crops participate. Decorative building objects never enter this system.
    [DisallowMultipleComponent]
    public sealed class GardenPlant : MonoBehaviour
    {
        [SerializeField] string plotId;
        ICrop crop;

        public string PlotId => plotId;
        public void Bind(ICrop plot)
        {
            if (plot == null || (plot.Kind != Kind.Flower && plot.Kind != Kind.Palm))
                throw new System.ArgumentException("Expected a flower or palm", nameof(plot));
            crop = plot;
        }
        public bool TryWater(bool raining)
        {
            if(!isActiveAndEnabled || crop==null || crop.Growth >= 4 || (raining || crop.Wet))return false;
            crop.Wet=true;
            return true;
        }
        public bool TryHarvest(out Item harvest)
        {
            harvest=Item.Empty;
            if(!isActiveAndEnabled || crop==null || crop.Growth < 4 || crop.Harvested)return false;
            crop.Harvested=true;
            harvest=crop.Kind==Kind.Palm?Item.Coconut:Item.Seed;
            return true;
        }

        public static bool NewDay(ICrop crop,bool raining)
        {
            if(crop == null || (crop.Kind != Kind.Palm && crop.Kind != Kind.Flower))return false;
            crop.Harvested=false;
            if(crop.Growth >= 4)return false;
            crop.Growth=System.Math.Min(4,crop.Growth+((raining || crop.Wet)?2:1));
            crop.Wet=false;
            return crop.Growth >= 4;
        }
    }
}
