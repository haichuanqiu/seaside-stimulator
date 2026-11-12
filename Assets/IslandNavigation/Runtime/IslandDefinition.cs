using UnityEngine;

namespace CoralBay.IslandNavigation {
 [CreateAssetMenu(menuName = "Coral Bay/Island Definition")]
 public sealed class IslandDefinition : ScriptableObject {
  public string id;
  public string displayName;
  [TextArea] public string description;
  public int purchasePrice;
  public string terrainDescription;
  public GameObject terrainPrefab;
  public GameObject layoutPrefab;
  public Vector3 viewTarget = new Vector3(-3.66f, 0, 33.62f);
  public float viewDistance = 125f;
 }
}
