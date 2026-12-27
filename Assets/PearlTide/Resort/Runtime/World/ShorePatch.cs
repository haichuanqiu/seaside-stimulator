using UnityEngine;

namespace PearlResort
{
    [RequireComponent(typeof(MeshCollider))]
    public sealed class ShorePatch : MonoBehaviour
    {
        [Tooltip("Optional navigation stop in open water beside this shore")]
        public Transform anchorage;
        MeshCollider surface;
        internal MeshCollider Surface => surface ? surface : surface=GetComponent<MeshCollider>();
    }
}
