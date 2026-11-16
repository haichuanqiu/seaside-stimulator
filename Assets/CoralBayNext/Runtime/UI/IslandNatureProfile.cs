using UnityEngine;
using System.Linq;
namespace CoralBayNext.Presentation
{
    // Configuration only. Discovery progress belongs to each island's save file.
    public sealed class IslandNatureProfile : MonoBehaviour
    {
        public NatureDiscoveryPoint[] GetSites()=>GetComponentsInChildren<NatureDiscoveryPoint>(true).Where(site=>site&&site.enabled&&site.gameObject.activeSelf).ToArray();
    }
}
