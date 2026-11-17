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
        public IslandDayNightManager dayNight;
        public void Open(ArrivalIslandDefinition island)
        {
            if(!world||!buildings||!buildings.editor||!inspirations||!inspirations.panel)throw new InvalidOperationException("岛屿管理器未配置完整。");
            if(!island||!island.environmentPrefab||!island.layoutSave)throw new InvalidOperationException("岛屿环境或布局未配置。");
            var layout=buildings.Read(island);
            var progress=inspirations.Read(island);
            var natureProgress=nature?IslandNatureManager.Read(island):null;
            try
            {
                world.Open(island);
                if(dayNight)dayNight.Open(world.EnvironmentTransform);
                buildings.Load(island,world.worldRoot.transform,layout);
                inspirations.Load(progress);
                if(nature)nature.Load(island,world.EnvironmentTransform,natureProgress);
                world.SetLoadedNodeCount(layout.nodes.Count);
            }
            catch{Clear();throw;}
        }
        public void Clear()
        {
            try{if(dayNight)dayNight.Clear();if(nature)nature.Clear();if(inspirations)inspirations.Clear();}
            finally{try{if(buildings)buildings.Clear();}finally{if(world)world.Close();}}
        }
    }
}
