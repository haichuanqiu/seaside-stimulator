using System;
using System.IO;
using UnityEngine;
namespace PearlTide.Presentation
{
    // Lives for the game session; switching islands does not reset the group wallet.
    public sealed class GlobalEconomyManager : MonoBehaviour
    {
        public EconomyManager Economy {get;private set;}
        float nextRefresh,nextSave;
        public void Initialize(ArrivalIslandCatalog catalog,BuildingWorldData buildings,long initialWallet,bool useInitialOwnership=true)
        {
            if(Economy!=null)return;
            var path=Path.Combine(IslandSaveSlot.ConstructionRoot,"Economy.json");ConstructionJournal.Recover(path);
            Economy=new EconomyManager(path,initialWallet,catalog.islands,buildings,DateTime.UtcNow,useInitialOwnership);
        }
        void Update()
        {
            if(Economy==null)return;
            if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+1;Economy.Advance(DateTime.UtcNow);}
            if(Time.unscaledTime>=nextSave && !Economy.LayoutWriteInProgress){nextSave=Time.unscaledTime+10;Save();}
        }
        void Save(){if(Economy==null)return;try{Economy.Save(DateTime.UtcNow);}catch(Exception e){Debug.LogError("经济数据保存失败："+e.Message);}}
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnApplicationQuit(){Save();}
        void OnDestroy(){Save();Economy?.Dispose();Economy=null;}
    }
}
