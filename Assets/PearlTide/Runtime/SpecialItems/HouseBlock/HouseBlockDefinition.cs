using UnityEngine;
using PearlTide.Presentation.BuildingGeometry;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
namespace PearlTide.Presentation
{
    [System.Serializable] public sealed class RoofMaterialOption
    {
        public string id;
        public string displayNameKey;
        public string displayName => GameText.Get(displayNameKey);
        public Material material;
        public string generatorId;
        public Color DefaultColor => material && material.HasProperty("_TipColor") ? material.GetColor("_TipColor") : material ? material.color : Color.white;
        public Color ColorFor(HouseBlockNode block,string slot) => block.surfaceColors.TryGetValue(slot,out var hex) && ColorUtility.TryParseHtmlString("#"+hex,out var color) ? color : DefaultColor;
    }
    [System.Serializable] public sealed class HouseMaterialSlot
    {
        public string id, displayName;
        public bool interior;
        public string scopeLabel;
        public RoofMaterialOption[] options = System.Array.Empty<RoofMaterialOption>();

        public string defaultId;
        public IEnumerable<RoofMaterialOption> Choices => options.Where(o=>o!=null && !string.IsNullOrWhiteSpace(o.id));
        public RoofMaterialOption Resolve(string choice) => Choices.FirstOrDefault(o=>o.id==(choice ?? defaultId)) ?? Choices.FirstOrDefault();
    }

    [System.Serializable] public sealed class HouseFrameSection
    {
        [Min(.1f)] public float height=1;
        [Range(0,1)] public float bottomWidth=1, topWidth;
    }
    [System.Serializable] public sealed class HouseFrameRoof
    {
        public int section;
        [Min(0)] public float extension;
    }

    [CreateAssetMenu(menuName="Coral Bay Next/House Block")]
    public sealed class HouseBlockDefinition : BuildingDefinition
    {
        public override bool CanPlaceFromHandbook => false;
        public override string NodeKind => HouseBlockNode.Kind;
        [Min(.1f)] public float width=9f, depth=7.8f, wallHeight=4.95f;
        public float wallBase=>HouseBlockNode.BaseOffset;
        public const string PlainId = "house-block-plain";
        public BuildingPartKind roofShape=BuildingPartKind.FlatRoof;
        // Sections are consecutive storeys; widths are fractions of the footprint.
        public HouseFrameSection[] frameSections=System.Array.Empty<HouseFrameSection>();
        public HouseFrameRoof[] frameRoofs=System.Array.Empty<HouseFrameRoof>();
        public bool openPavilion;
        public bool LevelPavilion=>openPavilion && pavilionRise<=0;
        public bool SupportsRoof(RoofMaterialOption option)
        {
            if(option==null)return false;
            if(option.id=="canvas" || option.id=="trellis")
                return openPavilion && roofShape==BuildingPartKind.AdjustableRidgeRoof && (option.id=="canvas" || LevelPavilion);
            return !(flatRoof || LevelPavilion) || option.id is "wood" or "plaster" or "limestone";
        }
        RoofMaterialOption[] RoofChoices=>roofMaterials.All(SupportsRoof)?roofMaterials:roofMaterials.Where(SupportsRoof).ToArray();
        [Min(0)] public float pavilionRise=1.8f;
        public bool SupportsCeilingShape=>!openPavilion && roofShape is (BuildingPartKind.ConeRoof or BuildingPartKind.AdjustableRidgeRoof);
        public bool FollowsRoof(HouseBlockNode node)=>SupportsCeilingShape && (node?.followRoofCeiling ?? true);
        public bool IsFrame=>frameSections.Length>0;
        public float SectionBase(int index)=>frameSections.Take(index).Sum(s=>s.height)*wallHeight;
        public float DefaultHeight=>IsFrame ? SectionBase(frameSections.Length) : wallHeight;
        public bool flatRoof=>roofShape==BuildingPartKind.FlatRoof;
        public bool SupportsUpperFloor=>HasTag("stackable");
        public float UpperSurfaceOffset=>roofShape==BuildingPartKind.Balcony?.23f:0f;
        public bool editableEaves = true;
        [Range(0,5)] public float defaultEave = .6f;
        public RoofMaterialOption[] roofMaterials = System.Array.Empty<RoofMaterialOption>();
        public string roofSlotNameKey = "slot.roof";
        public string roofSlotName => GameText.Get(roofSlotNameKey);
        public BoardwalkDefinition defaultBalconyRail;
        public static float? LevelGround(BuildingDocument doc,HouseNode house,int level)
        {
            var peer=doc.Children(house.id).OfType<HouseBlockNode>().FirstOrDefault(b=>b.floorIndex==level);
            if(peer!=null)return peer.GroundY;
            var floor=doc.Children(house.id).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==level);
            return floor==null ? null : house.transform.position.y+floor.elevation*house.transform.scale;
        }
        internal string FinishDefaultKey(string slot) => slot!=HouseBlockNode.RoofSlot ? slot :
            roofShape==BuildingPartKind.Balcony ? "terrace" :
            LevelPavilion ? "level-pavilion" : flatRoof ? "flat-top" : slot;

        string RoofScopeLabel => roofShape==BuildingPartKind.Balcony
            ? GameText.Get("HouseEditorUI.Materials.PresentSurfaceTabs.2")
            : LevelPavilion ? "平亭顶" : flatRoof ? "平顶" : "坡顶";

        internal void ApplyFinishDefaults(HouseBlockNode block,Dictionary<string,string> defaults)
        {
            if(defaults==null || defaults.Count==0)return;
            foreach(var slot in MaterialSlots())
            {
                string key=FinishDefaultKey(slot.id);
                string choice=defaults.GetValueOrDefault(key);
                if(choice!=null && slot.Choices.Any(o=>o.id==choice))block.SetMaterial(slot.id,choice);
                if(defaults.TryGetValue("color."+key,out var color))
                {
                    if(string.IsNullOrEmpty(color))block.surfaceColors.Remove(slot.id);else block.surfaceColors[slot.id]=color;
                }
            }
        }

        public void AddBlock(BuildingDocument document,HouseBlockNode block)
        {
            if(openPavilion && pavilionRise>0 && roofShape==BuildingPartKind.AdjustableRidgeRoof)block.leftExtension=block.rightExtension=1.6f;
            var house=document.Find(block.parentId) as HouseNode;
            if(house!=null)
            {
                // Existing floors keep their elevation when a room is added or replaced.
                var peer=document.Children(house.id).OfType<HouseBlockNode>().FirstOrDefault(b=>b.floorIndex==block.floorIndex);
                float ground=peer?.GroundY ?? (block.floorIndex>0 ? LevelGround(document,house,block.floorIndex) : null) ?? block.GroundY;
                int span=Mathf.Max(1,frameSections.Length);
                float height=IsFrame ? SectionBase(span) : wallHeight;
                float factor=height*block.transform.scale;
                float min=.1f,max=10;
                var above=LevelGround(document,house,block.floorIndex+span);
                if(above.HasValue)max=Mathf.Min(max,(above.Value-ground)/factor);
                if(span>1 && LevelGround(document,house,block.floorIndex+span-1) is float loft)
                    min=Mathf.Max(min,(loft-ground+.1f*block.transform.scale)/factor);
                if(min>max+.0001f)throw new System.InvalidOperationException(GameText.Get("HouseBlockDefinition.AddBlock.message"));
                block.dimensions.y=Mathf.Clamp(block.dimensions.y,min,max);
                block.transform.position.y=ground-wallBase*block.dimensions.y*block.transform.scale;
            }
            if(house!=null)
            {
                ApplyFinishDefaults(block,house.finishDefaults);
                var floorDefaults=document.Children(house.id).OfType<HouseFloorNode>().FirstOrDefault(f=>f.index==block.floorIndex);
                ApplyFinishDefaults(block,floorDefaults?.finishDefaults);
            }
            document.nodes.Add(block);
            for(int i=1;i<frameSections.Length;i++)
            {
                int level=block.floorIndex+i;
                if(house==null || document.Children(house.id).OfType<HouseFloorNode>().Any(f=>f.index==level))continue;
                float ground=block.GroundY+SectionBase(i)*block.dimensions.y*block.transform.scale;
                document.nodes.Add(new HouseFloorNode{id=System.Guid.NewGuid().ToString("N"),parentId=house.id,index=level,
                    elevation=(ground-house.transform.position.y)/house.transform.scale});
            }
            if(!defaultBalconyRail)return;
            edgeProvider.AddRailings(document,block,this,defaultBalconyRail,block.id,null);
        }
        public HouseFinishCatalog finishes;
        public HouseMaterialSlot[] surfaceSlots=System.Array.Empty<HouseMaterialSlot>();
        public IEnumerable<HouseMaterialSlot> MaterialSlots()
        {
            var choices=RoofChoices;
            if(choices.Length>0)yield return new HouseMaterialSlot{id=HouseBlockNode.RoofSlot,displayName=roofSlotName,scopeLabel=RoofScopeLabel,options=choices};
            if(finishes && openPavilion)
                yield return finishes.Slot("post","立柱","wood",scopeLabel:"立柱");
            if(finishes && !openPavilion)
            {
                yield return finishes.Slot(HouseBlockNode.WallSlot,GameText.Get("HouseBlockDefinition.MaterialSlots"),"plaster",scopeLabel:GameText.Get("HouseBlockDefinition.MaterialSlots.2"));
                yield return finishes.Slot(HouseBlockNode.InteriorWallSlot,GameText.Get("HouseBlockDefinition.MaterialSlots.3"),"plaster",interior:true);
                yield return finishes.Slot(HouseBlockNode.FloorSlot,GameText.Get("HouseBlockDefinition.MaterialSlots.4"),"wood",interior:true);
                yield return finishes.Slot(HouseBlockNode.CeilingSlot,GameText.Get("HouseEditorUI.Bind.6"),"plaster",interior:true);
            }
            foreach(var slot in surfaceSlots)
                if(slot!=null && !string.IsNullOrWhiteSpace(slot.id) && slot.id!=HouseBlockNode.RoofSlot)yield return slot;
        }
        public RoofMaterialOption RoofMaterial(string id)
        {
            var choices=RoofChoices;
            foreach(var option in choices)if(option.id==id)return option;
            return choices.Length>0?choices[0]:null;
        }
    }
}
