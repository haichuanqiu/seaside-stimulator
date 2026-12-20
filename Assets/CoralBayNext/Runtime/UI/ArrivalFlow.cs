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
        public event Action EntryStarted;
        public event Action<bool> EntryFinished;
        public Transform ArrivalShip { get; private set; }
        public Quaternion ArrivalLook { get; private set; }
        ArrivalVoyage voyage, standby;
        void WarmVoyage()
        {
            var prefab = Resources.Load<ArrivalVoyage>("CoralBayNext/ArrivalVoyage");
            if (!prefab) return;
            standby = Instantiate(prefab);
            standby.gameObject.SetActive(false);
            var last = islandController.LastIslandId;
            var origin = Array.Find(islands, i => i.definition.islandId == last) ?? islands[0];
            standby.Warm(origin.definition, islandWorld.SeaSurface);
        }

        void Awake()
        {
            IslandSaveSlot.Select(saveSlot);
            islands=catalog.islands.Select(definition=>new Island{definition=definition}).ToArray();
            if(islands.Length==0 || islands.Select(i=>i.definition.islandId).Distinct().Count()!=islands.Length)
                throw new InvalidOperationException("Island catalog must contain unique islands.");
            islandPage.SetActive(false);
            WarmVoyage();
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
            ArrivalShip = null;
            var canvas = GetComponent<Canvas>();
            bool canvasEnabled = canvas && canvas.enabled;
            try
            {
                var target=islands[index].definition;
                if(!Economy.Owns(target.islandId) && !Economy.TryPurchase(target.islandId,DateTime.UtcNow))return;
                // Read once while the current screen is still live. Geometry loads during the voyage.
                var layout = await islandController.islandScope.buildings.ReadAsync(target);
                if (!this) return;
                EntryStarted?.Invoke();
                if (!standby) WarmVoyage();
                if (standby)
                {
                    voyage = standby;
                    standby = null;
                    voyage.gameObject.SetActive(true);
                    voyage.Prepare(target, Camera.main);
                    if (canvas) canvas.enabled = false;
                }
                // Bind the destination sea and sky before the first visible deck frame.
                await islandController.OpenAsync(target, () =>
                    {
                        islandPage.SetActive(true);
                        if (voyage) voyage.EnvironmentReady(islandWorld, layout, islandController.islandScope.buildings.WorldData, Economy);
                    },
                    value => { if (voyage) voyage.Report(value); }, layout);
                if (voyage)
                {
                    ArrivalLook = voyage.DeckLook;
                    ArrivalShip = voyage.Board(islandController, Economy);
                }
                entered=true;
            }
            catch(OperationCanceledException) when(!this || destroyCancellationToken.IsCancellationRequested){}
            catch(Exception error){islandPage.SetActive(false);Debug.LogException(error,this);}
            finally
            {
                if (voyage) voyage.ReleaseCamera();
                if (canvas) canvas.enabled = canvasEnabled;
                try
                {
                    if (this) EntryFinished?.Invoke(entered);
                    if (entered && voyage) await voyage.HandOver();
                }
                catch (OperationCanceledException) when (!this || !voyage) { }
                finally
                {
                    if (voyage) Destroy(voyage.gameObject);
                    voyage = null;
                    IsEntering = false;
                }
            }
        }
        public void CollectSelected()
        {
            if(islandController.CurrentIsland)
                Economy.Collect(new[]{islandController.CurrentIsland.islandId},DateTime.UtcNow);
        }
        void OnDestroy()
        {
            if (voyage) Destroy(voyage.gameObject);
            if (standby) { standby.ReleaseCamera(); Destroy(standby.gameObject); }
            if(globalEconomy && Economy!=null)Economy.Changed-=SyncOwnership;
        }
    }
}
