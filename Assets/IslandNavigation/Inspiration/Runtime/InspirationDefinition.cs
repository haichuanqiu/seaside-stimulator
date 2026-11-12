using UnityEngine;
namespace CoralBay.Inspiration {
 [CreateAssetMenu(menuName="Coral Bay/Inspiration")]
 public sealed class InspirationDefinition : ScriptableObject {
  public string id;
  public string title;
  [TextArea] public string description;
  public string category;
 }
}
