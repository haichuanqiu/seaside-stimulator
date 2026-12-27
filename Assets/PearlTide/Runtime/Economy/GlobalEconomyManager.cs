using System;
using System.IO;
using UnityEngine;
namespace PearlTide.Presentation
{
    // Lives for the game session; switching islands does not reset the group wallet.
    public sealed class GlobalEconomyManager : MonoBehaviour
    {
        internal ConstructionSettlement Settlement {get; private set;}
        public EconomyManager Economy {get;private set;}
        public event Action Changed;
        void NotifyChanged() => Changed?.Invoke();
        float nextRefresh,nextSave;
        public void Initialize(ArrivalIslandCatalog catalog,BuildingWorldData buildings,long initialWallet,bool useInitialOwnership=true,bool creative=false)
        {
            if(Economy!=null)return;
            var path=Path.Combine(IslandSaveSlot.ConstructionRoot,"Economy.json");ConstructionJournal.Recover(path);
            Settlement=new ConstructionSettlement(buildings,catalog.islands,path,creative);
            Economy=new EconomyManager(initialWallet,catalog.islands.ConvertAll(i=>new IslandOffer(i.islandId,i.purchasePrice,creative || i.initiallyOwned)),
                Settlement,DateTime.UtcNow,useInitialOwnership);
            Economy.Changed+=NotifyChanged;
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
        // A title reset reloads this scene. Do not flush the old wallet during teardown.
        internal void DiscardSession()
        {
            if(Economy!=null)Economy.Changed-=NotifyChanged;
            Settlement=null;
            Economy=null;
        }
        void OnDestroy(){Save();DiscardSession();}
    }
}
