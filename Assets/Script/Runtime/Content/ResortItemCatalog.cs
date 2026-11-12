using System;
using System.Collections.Generic;
namespace Seaside {
public enum CatalogSection { Structure, Access, Openings, Roofs, Furniture, Water, Garden, Presets }
[Flags] public enum ItemFeatures { None=0, Roof=1, ExteriorClip=2, WallOpening=4, HousePreset=8, GroundAnchored=16, Hidden=32, WaterSurface=64, Structural=128 }
public sealed class ResortItemDefinition {
 public int SortOrder;public readonly int Id;public readonly string Name,Symbol;public readonly CatalogSection Section;public readonly ItemFeatures Features;public readonly float OpeningWidth,OpeningHeight;
 public ResortItemDefinition(int id,string name,string symbol,CatalogSection section,ItemFeatures features=ItemFeatures.None,float width=0,float height=0){Id=id;Name=name;Symbol=symbol;Section=section;Features=features;OpeningWidth=width;OpeningHeight=height;}
 public bool Has(ItemFeatures feature)=>(Features&feature)!=0;
}
// IDs are persisted in existing layouts. Append new entries; never reorder or recycle IDs.
public static class ResortItemCatalog {
 public static readonly string[] SectionNames=ResortContentLibrary.Current.sectionNames;
 static readonly ResortItemDefinition[] definitions=ReadDefinitions();
 static ResortItemDefinition[] ReadDefinitions(){var library=ResortContentLibrary.Current;int count=ResortContentLibrary.PlayerAssemblyId+1;foreach(var entry in library.presets)count=Math.Max(count,UnityEngine.JsonUtility.FromJson<ResortPresetDefinition>(entry.definition.text).id+1);var result=new ResortItemDefinition[count];for(int i=0;i<result.Length;i++){var d=library.Get(i);result[i]=new ResortItemDefinition(d.id,d.name,d.symbol,d.section,d.features,d.openingWidth,d.openingHeight){SortOrder=d.sortOrder};}return result;}
 public static readonly string[] Names=BuildNames();
 public static readonly int[][] EditorSections=BuildSections(false),WalkSections=BuildSections(true);
 static readonly int[][] replacements=BuildReplacements();
 public static int Count=>definitions.Length;
 public static ResortItemDefinition Get(int id)=>id>=0&&id<definitions.Length?definitions[id]:null;
 public static bool Has(int id,ItemFeatures feature)=>Get(id)?.Has(feature)==true;
 public static bool WalkAllowed(int id)=>id>=0&&id<Count&&ResortContentLibrary.Current.Get(id).walkAllowed;
 public static int[] Replacements(int id)=>id>=0&&id<Count?replacements[id]:Array.Empty<int>();
 public static string Symbol(int id)=>id<0?global::Seaside.LocalizedText.Get("2f8267a89ad55e6b"):Get(id)?.Symbol??global::Seaside.LocalizedText.Get("bbfd39f3cc657767");
 static string[] BuildNames(){var result=new string[definitions.Length];foreach(var item in definitions)result[item.Id]=item.Name;return result;}
 static int[][] BuildSections(bool walk){
  var lists=new List<int>[SectionNames.Length];for(int i=0;i<lists.Length;i++)lists[i]=new List<int>();
  var ordered=new List<ResortItemDefinition>(definitions);ordered.Sort((a,b)=>a.SortOrder.CompareTo(b.SortOrder));foreach(var item in ordered)if(!item.Has(ItemFeatures.Hidden)&&(!walk||WalkAllowed(item.Id)&&!item.Has(ItemFeatures.HousePreset)))lists[(int)item.Section].Add(item.Id);

  var result=new int[lists.Length][];for(int i=0;i<lists.Length;i++)result[i]=lists[i].ToArray();return result;
 }
 static int[][] BuildReplacements(){var result=new int[Count][];for(int i=0;i<Count;i++)result[i]=ResortContentLibrary.Current.Get(i).replacements;return result;}
}
}
