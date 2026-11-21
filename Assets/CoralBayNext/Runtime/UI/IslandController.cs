using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class IslandController : MonoBehaviour
    {
        const string LastIslandKey="CoralBayNext.LastIslandId";
        public static IslandController Instance { get; private set; }
        public ArrivalIslandWorld world;
        public IslandScopeManager islandScope;
        public event System.Action<ArrivalIslandDefinition,Transform> IslandOpened;
        public event System.Action IslandClosed;
        public ArrivalIslandDefinition CurrentIsland => world ? world.CurrentIsland : null;
        public IslandEnvironmentManager EnvironmentManager=>world&&world.EnvironmentTransform?world.EnvironmentTransform.GetComponent<IslandEnvironmentManager>():null;
        public IIslandDayNightController DayNight => islandScope ? islandScope.DayNight : null;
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
            if(!islandScope)throw new System.InvalidOperationException("岛屿作用域管理器未配置。");
            Close();
            islandScope.Open(definition);
            IslandOpened?.Invoke(definition,world.EnvironmentTransform);
            PlayerPrefs.SetString(LastIslandKey,definition.islandId);PlayerPrefs.Save();
        }
        public void Close(){if(world&&world.CurrentIsland){try{IslandClosed?.Invoke();}finally{islandScope.Clear();}}}
    }
}
