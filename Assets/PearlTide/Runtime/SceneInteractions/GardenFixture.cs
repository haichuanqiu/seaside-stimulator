using UnityEngine;

namespace PearlTide.Presentation
{
    // Scene identity survives baking. Cultivation owns growth, never the layout.
    public sealed class GardenFixture : MonoBehaviour
    {
        public string identity;
        public int stock;
        public void DisplayPreview(bool visible)
        {
            foreach(var r in GetComponentsInChildren<Renderer>(true))r.enabled=visible;
            foreach(var c in GetComponentsInChildren<Collider>(true))c.enabled=visible;
        }
    }

    public interface IGardenStock
    {
        int Capacity(int stock);
        bool Suitable(int stock,ref Vector3 point);
    }
}
