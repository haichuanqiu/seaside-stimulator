using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Authored structural units of a house. Separate from furniture and floor navigation.
    public sealed class HouseStructureBlock : MonoBehaviour
    {
        public string displayNameKey;
        public string displayName => GameText.Get(displayNameKey);
        public string descriptionKey;
        public string description => GameText.Get(descriptionKey);
        public int displayOrder;
    }
}
