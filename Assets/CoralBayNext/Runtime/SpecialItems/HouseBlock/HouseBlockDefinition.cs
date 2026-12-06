using UnityEngine;
using CoralBayNext.Presentation.BuildingGeometry;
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
        public Color DefaultColor => material && material.HasProperty("_TipColor") ? material.GetColor("_TipColor") : material ? material.color : Color.white;
        public Color ColorFor(HouseBlockNode block,string slot) => block.surfaceColors.TryGetValue(slot,out var hex) && ColorUtility.TryParseHtmlString("#"+hex,out var color) ? color : DefaultColor;
    }
    [System.Serializable] public sealed class HouseMaterialSlot
    {
        public string id, displayName;
        public RoofMaterialOption[] options = System.Array.Empty<RoofMaterialOption>();

        public string defaultId;
        public IEnumerable<RoofMaterialOption> Choices => options.Where(o=>o!=null && !string.IsNullOrWhiteSpace(o.id));
        public RoofMaterialOption Resolve(string choice) => Choices.FirstOrDefault(o=>o.id==(choice ?? defaultId)) ?? Choices.FirstOrDefault();
    }

    [CreateAssetMenu(menuName="Coral Bay Next/House Block")]
    public sealed class HouseBlockDefinition : BuildingDefinition
    {
        public override bool CanPlaceFromHandbook => false;
        public override string NodeKind => HouseBlockNode.Kind;
        [Min(.1f)] public float width=9f, depth=7.8f, wallHeight=4.95f;
        public float wallBase=>.26f;
        public const string PlainId = "house-block-plain";
        public BuildingPartKind roofShape=BuildingPartKind.FlatRoof;
        public bool flatRoof=>roofShape==BuildingPartKind.FlatRoof;
        public bool SupportsUpperFloor=>HasTag("stackable");
        public float UpperSurfaceOffset=>roofShape==BuildingPartKind.Balcony?.23f:0f;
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
        public HouseFinishCatalog finishes;
        public HouseMaterialSlot[] surfaceSlots=System.Array.Empty<HouseMaterialSlot>();
        public IEnumerable<HouseMaterialSlot> MaterialSlots()
        {
            if(roofMaterials.Length>0)yield return new HouseMaterialSlot{id=HouseBlockNode.RoofSlot,displayName=roofSlotName,options=roofMaterials};
            if(finishes)
            {
                yield return finishes.Slot(HouseBlockNode.WallSlot,"墙面","plaster");
                yield return finishes.Slot(HouseBlockNode.FloorSlot,"地板","wood");
                if(roofShape==BuildingPartKind.AdjustableRidgeRoof)yield return finishes.Slot("fascia","封檐板","paint");
                if(!flatRoof)yield return finishes.Slot(HouseBlockNode.CeilingSlot,"天花板","plaster");
            }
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
