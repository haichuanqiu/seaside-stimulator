using UnityEngine;
using CoralBayNext.Model.Buildings;

namespace CoralBayNext.Presentation
{
    public enum HouseFinishPattern { Wood, Limestone, Brick, ClayTile, Shingles, Metal, Concrete, Travertine, PoolTile }

    [CreateAssetMenu(menuName="Coral Bay Next/House Finish Catalog")]
    public sealed class HouseFinishCatalog : ScriptableObject
    {
        public RoofMaterialOption[] surfaces;
        public RoofMaterialOption[] walls;
        public RoofMaterialOption[] ceilings;
        public HouseMaterialSlot Slot(string id,string name,string defaultId,bool interior=false,string scopeLabel=null) =>
            new HouseMaterialSlot { id=id,interior=interior,scopeLabel=scopeLabel,displayName=name,defaultId=defaultId,
                options=id==HouseBlockNode.CeilingSlot && ceilings?.Length>0 ? ceilings :
                    id==HouseBlockNode.WallSlot || id==HouseBlockNode.InteriorWallSlot ? walls : surfaces };
    }
}
