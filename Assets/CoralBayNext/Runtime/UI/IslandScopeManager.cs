using System;
using UnityEngine;
namespace CoralBayNext.Presentation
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
        IslandUINavigation navigation;
        IslandMetadataSession metadata;
        public CoralBayNext.Simulation.IslandMetadata Metadata => metadata?.Data;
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
            CoralBayNext.Model.Buildings.BuildingDocument preparedLayout = null)
        {
            if(!world||!buildings||!buildings.editor||!inspirations||!inspirations.panel)throw new InvalidOperationException("岛屿管理器未配置完整。");
            if(!island||!island.environmentPrefab||!island.layoutSave)throw new InvalidOperationException("岛屿环境或布局未配置。");
            try
            {
                world.Open(island);
                environmentLighting = world.EnvironmentTransform.GetComponent<IIslandDayNightEnvironment>();
                if (environmentLighting == null) throw new InvalidOperationException("The island environment has no lighting provider.");
                environmentLighting.ActivateLighting();
                navigation = buildings.editor.navigation;
                buildings.editor.LayoutRestored += OnLayoutRestored;
                navigation.SectionChanged += OnSectionChanged;
                OnSectionChanged(navigation.Current);
                environmentReady();
                progress?.Invoke(.15f);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                var layout = preparedLayout ?? await buildings.ReadAsync(island);
                progress?.Invoke(LayoutStart);
                await buildings.LoadAsync(island, world.worldRoot.transform, layout,
                    fraction => progress?.Invoke(Mathf.Lerp(LayoutStart, LayoutEnd, fraction)));
                metadata = new IslandMetadataSession(new IslandMetadataStore(IslandSaveSlot.Root, island.islandId),
                    island.islandId, buildings.editor);
                progress?.Invoke(.8f);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                inspirations.Load(island, buildings.editor);
                progress?.Invoke(.85f);
                if(nature)nature.Load(island,world.EnvironmentTransform,IslandNatureManager.Read(island));
                world.SetLoadedNodeCount(layout.nodes.Count);
                progress?.Invoke(.9f);
            }
            catch{Clear();throw;}
        }
        public void Clear()
        {
            metadata?.Dispose();
            metadata = null;
            if (navigation) navigation.SectionChanged -= OnSectionChanged;
            if (buildings && buildings.editor && world) buildings.editor.LayoutRestored -= OnLayoutRestored;
            navigation = null;
            try
            {
                environmentLighting?.DeactivateLighting();
                if(nature)nature.Clear();
                if(inspirations)inspirations.Clear();
            }
            finally{environmentLighting=null;try{if(buildings)buildings.Clear();}finally{if(world)world.Close();}}
        }
    }
}
