using System;
using System.Collections.Generic;
namespace Seaside {
public enum CatalogSection { Structure, Access, Openings, Roofs, Furniture, Water, Garden, Presets }
[Flags] public enum ItemFeatures { None=0, Roof=1, ExteriorClip=2, WallOpening=4, HousePreset=8, GroundAnchored=16, Hidden=32 }
public sealed class ResortItemDefinition {
 public readonly int Id;public readonly string Name,Symbol;public readonly CatalogSection Section;public readonly ItemFeatures Features;public readonly float OpeningWidth,OpeningHeight;
 public ResortItemDefinition(int id,string name,string symbol,CatalogSection section,ItemFeatures features=ItemFeatures.None,float width=0,float height=0){Id=id;Name=name;Symbol=symbol;Section=section;Features=features;OpeningWidth=width;OpeningHeight=height;}
 public bool Has(ItemFeatures feature)=>(Features&feature)!=0;
}
// IDs are persisted in existing layouts. Append new entries; never reorder or recycle IDs.
public static class ResortItemCatalog {
 public static readonly string[] SectionNames={"结构","通行","门窗","屋顶","家具","水上","庭院","预设"};
 static readonly ResortItemDefinition[] definitions={
  new ResortItemDefinition(0,"水上别墅","屋",CatalogSection.Structure),
  new ResortItemDefinition(1,"私人泳池","池",CatalogSection.Water),
  new ResortItemDefinition(2,"海上滑梯","滑",CatalogSection.Water),
  new ResortItemDefinition(3,"悬空网床","网",CatalogSection.Water),
  new ResortItemDefinition(4,"木栈道","建",CatalogSection.Access,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(5,"双人床","床",CatalogSection.Furniture),
  new ResortItemDefinition(6,"沙发","座",CatalogSection.Furniture),
  new ResortItemDefinition(7,"餐桌","桌",CatalogSection.Furniture),
  new ResortItemDefinition(8,"日光躺椅","座",CatalogSection.Garden),
  new ResortItemDefinition(9,"椰子树","植",CatalogSection.Garden),
  new ResortItemDefinition(10,"遮阳伞","建",CatalogSection.Garden),
  new ResortItemDefinition(11,"室内绿植","植",CatalogSection.Furniture),
  new ResortItemDefinition(12,"通透窗户","窗",CatalogSection.Openings,ItemFeatures.WallOpening,2,1.4f),
  new ResortItemDefinition(13,"房间体块","建",CatalogSection.Structure,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(14,"室内硬装","建",CatalogSection.Structure,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(15,"圆锥屋顶","顶",CatalogSection.Roofs,ItemFeatures.Roof|ItemFeatures.ExteriorClip|ItemFeatures.GroundAnchored),
  new ResortItemDefinition(16,"阳台","建",CatalogSection.Access,ItemFeatures.ExteriorClip|ItemFeatures.GroundAnchored),
  new ResortItemDefinition(17,"双翼海景行宫（预设）","屋",CatalogSection.Presets,ItemFeatures.HousePreset),
  new ResortItemDefinition(18,"八角茅草屋顶","顶",CatalogSection.Roofs,ItemFeatures.Roof|ItemFeatures.ExteriorClip|ItemFeatures.GroundAnchored),
  new ResortItemDefinition(19,"直跑楼梯","阶",CatalogSection.Structure),
  new ResortItemDefinition(20,"落地排窗","窗",CatalogSection.Openings,ItemFeatures.WallOpening,3.4f,2.7f),
  new ResortItemDefinition(21,"木质栏杆","建",CatalogSection.Access,ItemFeatures.ExteriorClip),
  new ResortItemDefinition(22,"弧形泳池","池",CatalogSection.Water,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(23,"圆形下沉休息区","座",CatalogSection.Water,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(24,"海景凉亭","建",CatalogSection.Garden,ItemFeatures.ExteriorClip),
  new ResortItemDefinition(25,"圆形餐桌","桌",CatalogSection.Furniture),
  new ResortItemDefinition(26,"弧形露台","建",CatalogSection.Access,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(27,"原配圆形茅草屋顶","顶",CatalogSection.Roofs,ItemFeatures.Roof|ItemFeatures.GroundAnchored),
  new ResortItemDefinition(28,"海上木栈道","建",CatalogSection.Access,ItemFeatures.Hidden),
  new ResortItemDefinition(29,"自动开关木门","门",CatalogSection.Openings,ItemFeatures.WallOpening,1.3f,2.4f),
  new ResortItemDefinition(30,"地板空间","洞",CatalogSection.Structure,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(31,"房屋入口","口",CatalogSection.Access,ItemFeatures.GroundAnchored),
  new ResortItemDefinition(32,"水屋·私人泳池与网床（预设）","屋",CatalogSection.Presets,ItemFeatures.HousePreset),
  new ResortItemDefinition(33,"水屋·泳池滑梯套房（预设）","屋",CatalogSection.Presets,ItemFeatures.HousePreset)
 };
 static readonly int[][] replacementGroups={new[]{27,15,18},new[]{1,22},new[]{9,11},new[]{10,24},new[]{4,14,16,26},new[]{5,6,7,8,23,25},new[]{12,20,29}};
 public static readonly string[] Names=BuildNames();
 public static readonly int[][] EditorSections=BuildSections(false),WalkSections=BuildSections(true);
 static readonly int[][] replacements=BuildReplacements();
 public static int Count=>definitions.Length;
 public static ResortItemDefinition Get(int id)=>id>=0&&id<definitions.Length?definitions[id]:null;
 public static bool Has(int id,ItemFeatures feature)=>Get(id)?.Has(feature)==true;
 public static bool WalkAllowed(int id)=>id>0&&id<Count&&id!=17&&id!=28;
 public static int[] Replacements(int id)=>id>=0&&id<Count?replacements[id]:Array.Empty<int>();
 public static string Symbol(int id)=>id<0?"空":Get(id)?.Symbol??"建";
 static string[] BuildNames(){var result=new string[definitions.Length];foreach(var item in definitions)result[item.Id]=item.Name;return result;}
 static int[][] BuildSections(bool walk){
  var lists=new List<int>[SectionNames.Length];for(int i=0;i<lists.Length;i++)lists[i]=new List<int>();
  foreach(var item in definitions)if(!item.Has(ItemFeatures.Hidden)&&(!walk||WalkAllowed(item.Id)&&!item.Has(ItemFeatures.HousePreset)))lists[(int)item.Section].Add(item.Id);
  // Present the two compact villas before the large palace, as in the original preset menu.
  if(!walk)lists[(int)CatalogSection.Presets]=new List<int>{32,33,17};
  var result=new int[lists.Length][];for(int i=0;i<lists.Length;i++)result[i]=lists[i].ToArray();return result;
 }
 static int[][] BuildReplacements(){var result=new int[Count][];for(int i=0;i<Count;i++)result[i]=new[]{i};foreach(var group in replacementGroups)foreach(int id in group)result[id]=group;return result;}
}
}
