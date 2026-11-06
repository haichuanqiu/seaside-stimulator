using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
// The editor obtains item definitions and controller state through this boundary.
public static class ItemSystem {
 public static int Count=>ResortItemCatalog.Count;
 public static string[] Names=>ResortItemCatalog.Names;
 public static string[] SectionNames=>ResortItemCatalog.SectionNames;
 public static int[][] EditorSections=>ResortItemCatalog.EditorSections;
 public static int[][] WalkSections=>ResortItemCatalog.WalkSections;
 public static ResortItemDefinition Get(int id)=>ResortItemCatalog.Get(id);
 public static bool Has(int id,ItemFeatures feature)=>ResortItemCatalog.Has(id,feature);
 public static bool WalkAllowed(int id)=>ResortItemCatalog.WalkAllowed(id);
 public static int[] Replacements(int id)=>ResortItemCatalog.Replacements(id);
 public static string Symbol(int id)=>ResortItemCatalog.Symbol(id);
 public static ResortPresetDefinition Preset(int id)=>ResortContentLibrary.Current.Get(id);
 public static int PresetFor(ResortEditor.Item item)=>ResortContentLibrary.Current.PresetFor(item);
 public static ResortEditor.Item DefaultItem(int id)=>ResortContentLibrary.Current.DefaultItem(id);
 public static GameObject CreateVisual(int id)=>ResortContentLibrary.Current.CreateVisual(id);
 public static void Capture(GameObject instance,ResortEditor.Item item){
  if(item.controllerData==null)item.controllerData=new List<string>();
  ItemControllers.Capture(instance,item.controllerData);
 }
 public static void CaptureForSave(GameObject instance,ResortEditor.Item item){Capture(instance,item);ItemControllers.BeforeSave(instance,item);}
 public static void Rebind(GameObject instance,ResortEditor.Item item)=>ItemControllers.Bind(instance,item);
 public static void DrawEditor(GameObject instance,ItemEditorContext context)=>ItemControllers.DrawEditor(instance,context);
}
}
