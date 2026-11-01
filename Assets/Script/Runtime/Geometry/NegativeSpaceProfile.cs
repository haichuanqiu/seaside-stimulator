using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[CreateAssetMenu(menuName="Coral Atelier/Negative Space Profile")]
public class NegativeSpaceProfile:ScriptableObject {
 public CutAxis axis=CutAxis.Y;
 [Min(.001f)] public float contactDepth=.2f;
 public List<CutContour> contours=new List<CutContour>();
}
}
