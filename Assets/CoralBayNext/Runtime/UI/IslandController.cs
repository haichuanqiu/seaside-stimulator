using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandController : MonoBehaviour
    {
        const string LastIslandKey="CoralBayNext.LastIslandId";
        public static IslandController Instance { get; private set; }
        public ArrivalIslandWorld world;
        public event System.Action<ArrivalIslandDefinition,Transform> IslandOpened;
        public event System.Action IslandClosed;
        public ArrivalIslandDefinition CurrentIsland => world ? world.CurrentIsland : null;
        public string LastIslandId => PlayerPrefs.GetString(LastIslandKey, "");
        void Awake()
        {
            if(Instance && Instance!=this){Debug.LogError("Duplicate IslandController",this);enabled=false;return;}
            Instance=this;
        }
        void OnDestroy(){if(Instance==this)Instance=null;}
        public void Open(ArrivalIslandDefinition definition)
        {
            if(Instance!=this)throw new System.InvalidOperationException("Island controller is not active.");
            world.Open(definition);
            IslandOpened?.Invoke(definition,world.EnvironmentTransform);
            PlayerPrefs.SetString(LastIslandKey,definition.islandId);PlayerPrefs.Save();
        }
        public void Close(){if(world&&world.CurrentIsland){world.Close();IslandClosed?.Invoke();}}
    }
}
