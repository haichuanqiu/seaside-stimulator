using UnityEngine;
namespace Seaside {
public static class LagoonPalace {
 public const string Key="lagoon-palace";
 public static ResortEditor.Item Definition()=>ResortContentLibrary.Current.DefaultItem(17);
 public static GameObject Create()=>ResortContentLibrary.Current.CreateVisual(17);
 public static GameObject CreatePart(int kind)=>ResortContentLibrary.Current.CreateVisual(kind);
}
}
