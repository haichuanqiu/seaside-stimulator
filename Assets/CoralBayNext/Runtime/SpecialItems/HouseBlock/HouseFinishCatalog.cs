using UnityEngine;

namespace CoralBayNext.Presentation
{
    public enum HouseFinishPattern { Wood, Limestone, Brick, ClayTile, Shingles, Metal, Concrete, Travertine, PoolTile }

    [CreateAssetMenu(menuName="Coral Bay Next/House Finish Catalog")]
    public sealed class HouseFinishCatalog : ScriptableObject
    {
        public RoofMaterialOption[] surfaces;
        public HouseMaterialSlot Slot(string id,string name,string defaultId) =>
            new HouseMaterialSlot { id=id,displayName=name,defaultId=defaultId,options=surfaces };
    }
}
