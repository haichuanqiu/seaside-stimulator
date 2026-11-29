using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
namespace CoralBayNext.Presentation
{
    [System.Serializable] public sealed class RoofMaterialOption
    {
        public string id, displayName;
        public Material material;
        public string generatorId;
    }
    [System.Serializable] public sealed class HouseMaterialSlot
    {
        public string id, displayName;
        public RoofMaterialOption[] options = System.Array.Empty<RoofMaterialOption>();

        public IEnumerable<RoofMaterialOption> Choices => options.Where(o=>o!=null && !string.IsNullOrWhiteSpace(o.id));
        public RoofMaterialOption Resolve(string choice) => Choices.FirstOrDefault(o=>o.id==choice) ?? Choices.FirstOrDefault();
    }

    [CreateAssetMenu(menuName="Coral Bay Next/House Block")]
    public sealed class HouseBlockDefinition : BuildingDefinition
    {
        public override bool CanPlaceFromHandbook => false;
        public override string NodeKind => HouseBlockNode.Kind;
        [Min(.1f)] public float width=9f, depth=7.8f, wallHeight=4.95f;
        public float wallBase=>.26f;
        public const string PlainId = "house-block-plain";
        public bool flatRoof=>id==PlainId;
        public bool SupportsUpperFloor=>HasTag("stackable");
        public float UpperSurfaceOffset=>id=="house-block-balcony"?.23f:0f;
        public bool editableEaves = true;
        [Range(0,5)] public float defaultEave = .6f;
        public RoofMaterialOption[] roofMaterials = System.Array.Empty<RoofMaterialOption>();
        public string roofSlotName="屋面";
        public BoardwalkDefinition defaultBalconyRail;
        public void AddBlock(BuildingDocument document,HouseBlockNode block)
        {
            document.nodes.Add(block);
            if(!defaultBalconyRail)return;
            edgeProvider.AddRailings(document,block,this,defaultBalconyRail,block.id,null);
        }
        public HouseMaterialSlot[] surfaceSlots=System.Array.Empty<HouseMaterialSlot>();
        public IEnumerable<HouseMaterialSlot> MaterialSlots()
        {
            if(roofMaterials.Length>0)yield return new HouseMaterialSlot{id=HouseBlockNode.RoofSlot,displayName=roofSlotName,options=roofMaterials};
            foreach(var slot in surfaceSlots)
                if(slot!=null && !string.IsNullOrWhiteSpace(slot.id) && slot.id!=HouseBlockNode.RoofSlot)yield return slot;
        }
        public RoofMaterialOption RoofMaterial(string id)
        {
            foreach(var option in roofMaterials)if(option!=null&&option.id==id)return option;
            return roofMaterials.Length>0?roofMaterials[0]:null;
        }
    }
}
