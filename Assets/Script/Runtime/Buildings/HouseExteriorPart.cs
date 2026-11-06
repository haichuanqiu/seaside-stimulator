using UnityEngine;
namespace Seaside {
public enum HouseExteriorPartKind { Deck, Seam, Support }
public sealed class HouseExteriorPart:MonoBehaviour {
 public HouseExteriorPartKind kind;
}
}
