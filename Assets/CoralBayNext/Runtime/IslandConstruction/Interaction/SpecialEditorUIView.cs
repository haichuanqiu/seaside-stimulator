using UnityEngine;

namespace CoralBayNext.Presentation
{
    public abstract class SpecialEditorUIView : MonoBehaviour
    {
        public BuildingPropertiesUI properties;
        public abstract void Bind(IslandBuildingEditor owner,SpecialBuildingHandler handler);
        public virtual void SetSelected(bool selected)
        {
            if(properties)properties.gameObject.SetActive(selected);
        }
    }
}
