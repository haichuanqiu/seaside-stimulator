using UnityEngine;
namespace CoralBayNext.Presentation
{
    [System.Serializable] public sealed class RoofMaterialOption
    {
        public string id, displayName;
        public Material material;
        public string generatorId;
    }
    [CreateAssetMenu(menuName="Coral Bay Next/House Block")]
    public sealed class HouseBlockDefinition : BuildingDefinition
    {
        [Min(.1f)] public float width=9f, depth=7.8f, wallHeight=4.95f;
        public float wallBase=>.26f;
        public bool flatRoof=>id=="house-block-plain";
        public bool SupportsUpperFloor=>HasTag("stackable");
        public float UpperSurfaceOffset=>id=="house-block-balcony"?.23f:0f;
        public bool editableEaves = true;
        [Range(0,5)] public float defaultEave = .6f;
        public RoofMaterialOption[] roofMaterials = System.Array.Empty<RoofMaterialOption>();
        public RoofMaterialOption RoofMaterial(string id)
        {
            foreach(var option in roofMaterials)if(option!=null&&option.id==id)return option;
            return roofMaterials.Length>0?roofMaterials[0]:null;
        }
    }
}
