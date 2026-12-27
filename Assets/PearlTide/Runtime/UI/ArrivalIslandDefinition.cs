using UnityEngine;
using System;
namespace PearlTide.Presentation
{
    [Serializable] public sealed class NatureDiscoverySite
    {
        public string id;
        public string displayNameKey;
        public string displayName => GameText.Get(displayNameKey);
        public GameObject fishPrefab;
        public Vector3 position;
        public float fishScale=1,discoveryDistance=10;
    }
    [CreateAssetMenu(menuName="Coral Bay Next/Arrival Island")]
    public sealed class ArrivalIslandDefinition : ScriptableObject
    {
        public string islandId;
        public string displayNameKey;
        public string displayName => GameText.Get(displayNameKey);
        public Sprite mapIcon;
        public Texture2D chartPreview;
        public Vector2 mapPosition;
        [Min(5)] public float chartRadius=35;
        public string chartNoteKey;
        public string chartNote => GameText.Get(chartNoteKey);
        public int purchasePrice, initialIncome, initialUncollected;
        public bool initiallyOwned;
        public GameObject environmentPrefab;
        public IslandEnvironmentSettings environmentSettings = IslandEnvironmentSettings.Tropical;
        public InspirationDefinition[] inspirations = Array.Empty<InspirationDefinition>();
        public TextAsset layoutSave;
        [Tooltip("可选。指定包含交互组件的建筑预制体后，该岛只读取场景，不加载或覆盖建筑布局。")]
        public GameObject bakedBuildings;
        public Vector3 viewTarget=new Vector3(-3.66f,0,33.62f);
        public float viewDistance=125,viewYaw=-35,viewPitch=40;
        [Tooltip("Spawn on the ground below this island-local position when entering Walk In.")]
        public bool useWalkArrival;
        public Vector3 walkArrivalPoint;
        public float walkArrivalYaw;
        public string[] terrainFeatureKeys = Array.Empty<string>();
        public string[] terrainFeatures => Array.ConvertAll(terrainFeatureKeys, GameText.Get);
        [HideInInspector]
        public NatureDiscoverySite[] natureSites=Array.Empty<NatureDiscoverySite>();
        [Tooltip("North-up island map centered on viewTarget, spanning twice mapHalfSize.")]
        public Sprite localMapSprite;
        public float mapHalfSize=95;
    }
}
