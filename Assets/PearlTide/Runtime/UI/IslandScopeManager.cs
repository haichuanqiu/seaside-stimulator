using System;
using UnityEngine;
namespace PearlTide.Presentation
{
    // One coordinator owns the current island's read, injection and teardown sequence.
    public sealed class IslandScopeManager : MonoBehaviour
    {
        internal const float LayoutStart = .28f, LayoutEnd = .79f;
        public ArrivalIslandWorld world;
        public IslandBuildingStateManager buildings;
        public IslandInspirationStateManager inspirations;
        public IslandNatureManager nature;
        IIslandDayNightEnvironment environmentLighting;
        public IslandUINavigation Navigation { get; internal set; }
        IslandBuildingStateManager activeLayout;
        IslandMetadataSession metadata;
        public PearlTide.Simulation.IslandMetadata Metadata => metadata?.Data;
        public IIslandDayNightController DayNight => environmentLighting?.DayNight;

        void OnLayoutRestored()
        {
            world.ResetInteractions(InteractionReset.LayoutRestored);
        }

        void OnSectionChanged(IslandUINavigation.Section section)
        {
            DayNight?.SetPaused(section == IslandUINavigation.Section.Build, IslandClockPause.Building);
        }
        public async Awaitable OpenAsync(ArrivalIslandDefinition island, Action environmentReady, Action<float> progress = null,
            BuildingArrival preparedLayout = null)
        {
            if(!world||!inspirations||!inspirations.panel)throw new InvalidOperationException("岛屿管理器未配置完整。");
            if(!island||!island.environmentPrefab||(!island.layoutSave && !island.bakedBuildings))throw new InvalidOperationException("岛屿环境或布局未配置。");
            if (!island.bakedBuildings && (!buildings || !buildings.editor))
                throw new InvalidOperationException("可编辑岛屿缺少建造编辑器。");
            try
            {
                world.Open(island);
                environmentLighting = world.EnvironmentTransform.GetComponent<IIslandDayNightEnvironment>();
                if (environmentLighting == null) throw new InvalidOperationException("The island environment has no lighting provider.");
                environmentLighting.ActivateLighting();
                if (Navigation)
                {
                    Navigation.SectionChanged += OnSectionChanged;
                    OnSectionChanged(Navigation.Current);
                }
                environmentReady();
                progress?.Invoke(.15f);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                if(!island.bakedBuildings)
                {
                    activeLayout = buildings;
                    activeLayout.editor.LayoutRestored += OnLayoutRestored;
                    var arrival=preparedLayout ?? await BuildingArrival.Prepare(buildings,island);
                    progress?.Invoke(LayoutStart);
                    await arrival.Restore(island,world.worldRoot.transform,
                        fraction=>progress?.Invoke(Mathf.Lerp(LayoutStart,LayoutEnd,fraction)));
                    metadata=new IslandMetadataSession(new IslandMetadataStore(IslandSaveSlot.ConstructionRoot,island.islandId),
                        island.islandId,buildings.editor);
                }
                progress?.Invoke(.8f);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                inspirations.Load(island);
                progress?.Invoke(.85f);
                if(nature)nature.Load(island,world.EnvironmentTransform,IslandNatureManager.Read(island));
                progress?.Invoke(.9f);
            }
            catch{Clear();throw;}
        }
        public void Clear()
        {
            metadata?.Dispose();
            metadata = null;
            if (Navigation) Navigation.SectionChanged -= OnSectionChanged;
            var layout = activeLayout;
            activeLayout = null;
            if (layout && layout.editor) layout.editor.LayoutRestored -= OnLayoutRestored;
            try
            {
                environmentLighting?.DeactivateLighting();
                if(nature)nature.Clear();
                if(inspirations)inspirations.Clear();
            }
            finally{environmentLighting=null;try{if(layout)layout.Clear();}finally{if(world)world.Close();}}
        }
    }
}
