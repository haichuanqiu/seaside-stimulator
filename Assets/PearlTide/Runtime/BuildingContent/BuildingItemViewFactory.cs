using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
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
            if(definition.HasTag("plant"))GardenDetail.Attach(model);
            foreach(var lamp in model.GetComponentsInChildren<Light>(true))
                if(lamp.type is LightType.Point or LightType.Spot && !lamp.TryGetComponent<RoomLamp>(out _))
                    lamp.gameObject.AddComponent<RoomLamp>();
            root.FixedProfiles=FixedBuildingProfiles.Attach(root.transform,definition);
            foreach (var setup in model.GetComponentsInChildren<IBuildingItemSetup>(true))
                setup.InitializeView(root);
            root.SetParts(model.GetComponentsInChildren<IBuildingItemViewPart>(true));
        }
    }
}
