using UnityEngine;
using System;
namespace CoralBayNext.Presentation
{
    [Serializable] public sealed class NatureDiscoverySite
    {
        public string id,displayName;
        public GameObject fishPrefab;
        public Vector3 position;
        public float fishScale=1,discoveryDistance=10;
    }
    [CreateAssetMenu(menuName="Coral Bay Next/Arrival Island")]
    public sealed class ArrivalIslandDefinition : ScriptableObject
    {
        public string islandId;
        public string displayName;
        public Sprite mapIcon;
        public Vector2 mapPosition;
        public int purchasePrice, initialIncome, initialUncollected;
        public bool initiallyOwned;
        public GameObject environmentPrefab;
        public TextAsset layoutSave;
        public Vector3 viewTarget=new Vector3(-3.66f,0,33.62f);
        public float viewDistance=125,viewYaw=-35,viewPitch=40;
        public string[] terrainFeatures=Array.Empty<string>();
        [HideInInspector]
        public NatureDiscoverySite[] natureSites=Array.Empty<NatureDiscoverySite>();
        public float mapHalfSize=95;
    }
}
