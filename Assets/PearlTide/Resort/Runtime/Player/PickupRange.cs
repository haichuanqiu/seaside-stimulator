using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    public sealed class PickupRange : MonoBehaviour
    {
        IslandPlay owner;
        internal void Initialize(IslandPlay session) => owner = session;
        void LateUpdate()
        {
            if (owner && owner.Ready) owner.PresentInteractions();
        }

        public readonly List<Collectible> nearby=new();
        void OnTriggerEnter(Collider other)
        {
            if(other.TryGetComponent<Collectible>(out var item)&&!nearby.Contains(item))nearby.Add(item);
        }
        void OnTriggerExit(Collider other)
        {
            if(other.TryGetComponent<Collectible>(out var item))nearby.Remove(item);
        }
        void OnDisable()=>nearby.Clear();
    }
}
