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
            var root = holder.GetComponent<NodeView>();
            var definition = (BuildingItemDefinition)root.Definition;
            var model = Object.Instantiate(definition.prefab,root.transform,false);
            root.FixedProfiles=FixedBuildingProfiles.Attach(root.transform,definition);
            foreach (var setup in model.GetComponentsInChildren<IBuildingItemSetup>(true))
                setup.InitializeView(root);
            root.SetParts(model.GetComponentsInChildren<IBuildingItemViewPart>(true));
        }
    }
}
