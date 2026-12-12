using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public interface IBuildingItemViewPart
    {
        void ApplyItem(ItemNode item);
    }

    public interface IBuildingItemSetup
    {
        void InitializeView(NodeView root);
    }

    internal sealed class BuildingItemViewFactory : INodeViewFactory
    {
        public string NodeKind => ItemNode.Kind;
        public void CreateView(BuildingNode node, GameObject holder)
        {
            var item = (ItemNode)node;
            var root = holder.GetComponent<NodeView>();
            var definition = (BuildingItemDefinition)root.Definition;
            var model = Object.Instantiate(definition.prefab,root.transform,false);
            root.FixedProfiles=FixedBuildingProfiles.Attach(root.transform,definition);
            foreach (var setup in model.GetComponentsInChildren<IBuildingItemSetup>(true))
                setup.InitializeView(root);
            root.SetParts(model.GetComponentsInChildren<IBuildingItemViewPart>(true));
            var cutters = model.GetComponentsInChildren<RuntimeNegativeSpace>(true).Where(c => c.volume).ToArray();
            for (int i = 0; i < Mathf.Min(cutters.Length,item.openings.Length); i++)
            {
                cutters[i].volume.center = item.openings[i].center;
                cutters[i].volume.size = item.openings[i].size;
            }
        }
    }
}
