using UnityEngine;

namespace PearlTide.Presentation
{
    // Each row corresponds to one category button on the existing PortView.
    [CreateAssetMenu(menuName = "Pearl Tide/Workshop Catalog")]
    public sealed class WorkshopCatalog : ScriptableObject
    {
        [System.Serializable]
        public sealed class Category
        {
            public string islandLabel;
            public Filter[] filters;
            public string[] islandItems;
            public bool includeDinnerPlan;

        }
        [System.Serializable]
        public sealed class Filter
        {
            public string label;
            public bool sunkenForms;
            public string[] items;
        }
        public GameObject filterPrefab;
        public Category[] categories;
    }
}
