using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 Vector2 catalogScroll;
 static int[][] catalog=>ItemSystem.EditorSections;
 public static bool IsRoof(int kind)=>ItemSystem.Has(kind,ItemFeatures.Roof);
 public static bool IsExteriorClipped(int kind)=>ItemSystem.Has(kind,ItemFeatures.ExteriorClip);
}
}
