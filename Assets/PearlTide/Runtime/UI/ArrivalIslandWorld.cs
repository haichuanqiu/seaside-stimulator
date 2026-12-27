using PearlTide.Model;
using UnityEngine;
namespace PearlTide.Presentation
{
    // One scene camera; environment and layout are loaded from the selected island definition.
    public sealed class ArrivalIslandWorld : MonoBehaviour
    {
        [System.NonSerialized] public GameObject worldRoot;
        public ArrivalIslandDefinition CurrentIsland {get;private set;}
        public IslandBuildingEditor buildingEditor;
        GameObject environment;
        public Transform EnvironmentTransform => environment ? environment.transform : null;
        public IIslandSeaSurface SeaSurface { get; private set; }
        public IslandEnvironmentSettings EnvironmentSettings { get; private set; }
        static readonly int WindId = Shader.PropertyToID("_CoralIslandWind");
        static readonly int WavesId = Shader.PropertyToID("_CoralIslandWaves");
        Vector4 previousWind, previousWaves;
        bool windBound;

        public void SetEnvironmentSettings(IslandEnvironmentSettings settings)
        {
            if (!CurrentIsland) throw new System.InvalidOperationException("Open an island before changing its environment.");
            settings = settings.Validated();
            settings.Save(CurrentIsland.islandId);
            ApplyEnvironment(settings);
        }

        void ApplyEnvironment(IslandEnvironmentSettings settings)
        {
            EnvironmentSettings = settings;
            Shader.SetGlobalVector(WindId, new Vector4(settings.windDirection.x, settings.windDirection.y,
                settings.windStrength, settings.windSpeed));
            Shader.SetGlobalVector(WavesId, new Vector4(settings.waveHeight, settings.waveSpeed, 0, 1));
            InitializeEnvironmentConsumers(worldRoot);
        }

        internal void InitializeEnvironmentConsumers(GameObject subtree)
        {
            foreach (var consumer in subtree.GetComponentsInChildren<IIslandEnvironmentConsumer>(true))
                consumer.ApplyEnvironment(EnvironmentSettings);
        }
        public void Open(ArrivalIslandDefinition definition)
        {
            if(!definition||!definition.environmentPrefab||(!definition.layoutSave && !definition.bakedBuildings))
                throw new System.InvalidOperationException("请配置岛屿环境和建筑布局或烘焙预制体。");
            Close();
            try
            {
                worldRoot=new GameObject("Island Runtime Content");worldRoot.transform.SetParent(transform,false);
                environment=Instantiate(definition.environmentPrefab,worldRoot.transform,false);
                worldRoot.AddComponent<BeachExcavation>().Bind(environment);
                if(definition.bakedBuildings)
                    Instantiate(definition.bakedBuildings,worldRoot.transform,false);
                GardenDetail.Attach(environment);
                environment.name=definition.islandId+" Environment";
                if (environment.TryGetComponent<IslandReefGardens>(out var reef)) reef.SetIslandSeed(definition.islandId);
                SeaSurface=environment.GetComponentInChildren<IIslandSeaSurface>();
                CurrentIsland=definition;
                previousWind=Shader.GetGlobalVector(WindId);
                previousWaves=Shader.GetGlobalVector(WavesId);
                windBound=true;
                ApplyEnvironment(IslandEnvironmentSettings.Load(definition));
                worldRoot.SetActive(true);
            }
            catch {Close();throw;}
        }
        public void ResetInteractions(InteractionReset reason)
        {
            if (!worldRoot) return;
            foreach (var participant in worldRoot.GetComponentsInChildren<IIslandInteraction>(true))
                participant.ResetInteraction(reason);
        }

        public void Close()
        {
            ReleaseEnvironment();
            if (worldRoot)
            {
                worldRoot.SetActive(false);
                if (Application.IsPlaying(worldRoot)) Destroy(worldRoot);
                else DestroyImmediate(worldRoot);
                worldRoot = null;
            }
            environment=null;
            SeaSurface=null;
            CurrentIsland=null;
        }
        void ReleaseEnvironment()
        {
            if (windBound)
            {
                Shader.SetGlobalVector(WindId, previousWind);
                Shader.SetGlobalVector(WavesId, previousWaves);
            }
            windBound=false;
            EnvironmentSettings=default;
        }
        void OnDestroy() => ReleaseEnvironment();

    }
}
