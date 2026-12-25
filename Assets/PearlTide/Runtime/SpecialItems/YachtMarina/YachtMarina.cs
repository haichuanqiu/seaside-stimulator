using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class YachtMarina : MonoBehaviour
    {
        [SerializeField] Transform berth;
        public Transform Berth => berth;
    }
}
