using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class ArrivalFlow : MonoBehaviour
    {
        public sealed class Island
        {
            public ArrivalIslandDefinition definition;
            public string name => definition.displayName;
            public int price => definition.purchasePrice;
            public bool owned;
        }

        public GameObject islandPage;
        public ArrivalIslandCatalog catalog;
        public ArrivalIslandWorld islandWorld;
        public IslandController islandController;
        public GlobalEconomyManager globalEconomy;
        [SerializeField] string saveSlot = "IslandCareer";
        [Min(0)] public int wallet=500000;
        public Island[] islands { get; private set; }
        public EconomyManager Economy => globalEconomy.Economy;
        public bool IsEntering { get; private set; }
        public event Action<bool> EntryFinished;

        void Awake()
        {
            IslandSaveSlot.Select(saveSlot);
            islands=catalog.islands.Select(definition=>new Island{definition=definition}).ToArray();
            if(islands.Length==0 || islands.Select(i=>i.definition.islandId).Distinct().Count()!=islands.Length)
                throw new InvalidOperationException("Island catalog must contain unique islands.");
            islandPage.SetActive(false);
            var displayFont = IslandUIFont.Display;
            foreach(var label in GetComponentsInChildren<Text>(true))label.font=displayFont;
            try
            {
                globalEconomy.Initialize(catalog,islandController.islandScope.buildings.WorldData,wallet,false);
                Economy.Changed+=SyncOwnership;
                SyncOwnership();
            }
            catch(Exception error){Debug.LogException(error,this);}
        }
        void SyncOwnership()
        {
            foreach(var island in islands)island.owned=Economy.Owns(island.definition.islandId);
        }
        public async void TravelTo(int index)
        {
            if(IsEntering || index<0 || index>=islands.Length || Economy==null)return;
            IsEntering=true;
            bool entered=false;
            try
            {
                var target=islands[index].definition;
                if(!Economy.Owns(target.islandId) && !Economy.TryPurchase(target.islandId,DateTime.UtcNow))return;
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                await islandController.OpenAsync(target,()=>islandPage.SetActive(true));
                entered=true;
            }
            catch(OperationCanceledException) when(!this || destroyCancellationToken.IsCancellationRequested){}
            catch(Exception error){islandPage.SetActive(false);Debug.LogException(error,this);}
            finally
            {
                IsEntering=false;
                if(this)EntryFinished?.Invoke(entered);
            }
        }
        public void CollectSelected()
        {
            if(islandController.CurrentIsland)
                Economy.Collect(new[]{islandController.CurrentIsland.islandId},DateTime.UtcNow);
        }
        void OnDestroy()
        {
            if(globalEconomy && Economy!=null)Economy.Changed-=SyncOwnership;
        }
    }
}
