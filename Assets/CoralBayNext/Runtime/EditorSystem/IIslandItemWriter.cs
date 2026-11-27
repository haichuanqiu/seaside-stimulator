using System;
using UnityEngine;

namespace CoralBayNext.Presentation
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

    // Optional island-scoped JSON committed atomically with an item edit.
    [Serializable]
    public sealed class IslandSaveAttachment
    {
        public string folder, json;
    }

    public sealed partial class IslandBuildingEditor : IIslandItemWriter
    {
        string updatedWorldItem;
        public void SaveItem(string instanceId, IslandItemPlacement item, IslandSaveAttachment attachment = null)
        {
            if (editing || Session == null || Session.StateId != savedState)
                throw new InvalidOperationException("Finish the current layout edit first.");
            if (string.IsNullOrWhiteSpace(instanceId) || !item.definition || catalog.Find(item.definition.id) != item.definition)
                throw new ArgumentException("A stable instance ID and a registered item definition are required.");
            updatedWorldItem = instanceId;
            bool moved = false;
            try
            {
                string error = CommitWalkEdit(() => Session.Execute("保存岛屿物品", doc => {
                    var existing = doc.Find(instanceId);
                    var node = existing as CoralBayNext.Model.Buildings.ItemNode;
                    if (existing != null && (node == null || node.itemId != item.definition.id))
                        throw new InvalidOperationException("The ID belongs to a different item.");
                    moved = node != null && (node.transform.position != item.position ||
                        !Mathf.Approximately(Mathf.DeltaAngle(node.transform.yaw, item.yaw), 0f));
                    if (node == null)
                    {
                        node = new CoralBayNext.Model.Buildings.ItemNode { id = instanceId, parentId = "",
                            name = item.definition.displayName, itemId = item.definition.id };
                        doc.nodes.Add(node);
                    }
                    doc.SetWorld(instanceId, new CoralBayNext.Model.WorldPose(item.position, item.yaw, node.transform.scale));
                }), true, attachment);
                if (error != null) throw new InvalidOperationException(error);
                if (moved && TryGetNodeObject(instanceId, out var root))
                    foreach (var interaction in root.GetComponentsInChildren<IIslandInteraction>(true))
                        interaction.ResetInteraction(InteractionReset.LayoutRestored);
                ResidentAttractionMap.ForIsland(content.parent).Refresh();
            }
            finally { updatedWorldItem = null; }
        }
    }
}
