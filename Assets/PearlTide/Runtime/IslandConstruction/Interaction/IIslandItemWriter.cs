using System;
using UnityEngine;

namespace PearlTide.Presentation
{
    // World-space placement. A caller can retain the instance ID and edit the same catalog item later.
    public struct IslandItemPlacement
    {
        public BuildingItemDefinition definition;
        public Vector3 position;
        public float yaw;
    }

    public interface IIslandItemWriter
    {
        void SaveItem(string instanceId, IslandItemPlacement item, IslandSaveAttachment attachment = null);
    }


}
