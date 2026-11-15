using UnityEngine;
namespace CoralBayNext.Presentation
{
    // Authored structural units of a house. Separate from furniture and floor navigation.
    public sealed class HouseStructureBlock : MonoBehaviour
    {
        public string displayName;
        [TextArea] public string description;
        public int displayOrder;
    }
}
