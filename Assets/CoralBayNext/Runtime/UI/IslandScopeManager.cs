using System;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // One coordinator owns the current island's read, injection and teardown sequence.
    public sealed class IslandScopeManager : MonoBehaviour
    {
        public ArrivalIslandWorld world;
        public IslandBuildingStateManager buildings;
        public IslandInspirationStateManager inspirations;
        public IslandNatureManager nature;
        IIslandDayNightEnvironment environmentLighting;
        IslandUINavigation navigation;
        public IIslandDayNightController DayNight => environmentLighting?.DayNight;

        float arrivalHour;
        void OnLayoutRestored()
        {
            world.ResetInteractions(InteractionReset.LayoutRestored);
            DayNight?.SetHour(arrivalHour);
        }

        void OnSectionChanged(IslandUINavigation.Section section)
        {
            DayNight?.SetPaused(section == IslandUINavigation.Section.Build, IslandClockPause.Building);
        }
        public async Awaitable OpenAsync(ArrivalIslandDefinition island, Action environmentReady)
        {
            if(!world||!buildings||!buildings.editor||!inspirations||!inspirations.panel)throw new InvalidOperationException("岛屿管理器未配置完整。");
            if(!island||!island.environmentPrefab||!island.layoutSave)throw new InvalidOperationException("岛屿环境或布局未配置。");
            try
            {
                world.Open(island);
                environmentLighting = world.EnvironmentTransform.GetComponent<IIslandDayNightEnvironment>();
                if (environmentLighting == null) throw new InvalidOperationException("The island environment has no lighting provider.");
                environmentLighting.ActivateLighting();
                arrivalHour = DayNight?.Hour ?? 0;
                navigation = buildings.editor.navigation;
                buildings.editor.LayoutRestored += OnLayoutRestored;
                navigation.SectionChanged += OnSectionChanged;
                OnSectionChanged(navigation.Current);
                environmentReady();
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                var layout=await buildings.ReadAsync(island);
                await buildings.LoadAsync(island,world.worldRoot.transform,layout);
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                inspirations.Load(inspirations.Read(island));
                if(nature)nature.Load(island,world.EnvironmentTransform,IslandNatureManager.Read(island));
                world.SetLoadedNodeCount(layout.nodes.Count);
            }
            catch{Clear();throw;}
        }
        public void Clear()
        {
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
