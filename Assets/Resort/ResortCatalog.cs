using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Vector2 catalogScroll;
 static readonly int[][] catalog=ResortItemCatalog.EditorSections;
 public static bool IsRoof(int kind)=>ResortItemCatalog.Has(kind,ItemFeatures.Roof);
 public static bool IsExteriorClipped(int kind)=>ResortItemCatalog.Has(kind,ItemFeatures.ExteriorClip);
}
}
