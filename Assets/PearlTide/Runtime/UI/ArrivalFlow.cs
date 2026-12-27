using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public static class ArrivalPolicy
    {
        public const int LargeLayout = 200;

        // Sample real view creation across frames, excluding island setup and deferred meshes.
        // Don't switch presentation late or extend a fast load to collect a sample.
        public static bool ShouldSail(int nodes, double elapsedSeconds, float layoutFraction)
        {
            if (nodes < LargeLayout || elapsedSeconds < .25 || layoutFraction <= 0 || layoutFraction >= .5f)
                return false;
            double remainingSeconds = elapsedSeconds * (1 - layoutFraction) / layoutFraction;
            return remainingSeconds >= 1.25;
        }
    }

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
        // Additive launchers can choose an isolated profile before any stores open.
        internal static event Action<ArrivalFlow> Initializing;
        [SerializeField] internal string saveSlot = "Archipelago";
        [Min(0)] public int wallet=750;
        public bool IsCreative { get; private set; }
        public string ModeName => IsCreative ? "创造模式" : "普通模式";
        public Island[] islands { get; private set; }
        public EconomyManager Economy => globalEconomy.Economy;
        public Life.IslandLife Office { get; private set; }
        public bool IsEntering { get; private set; }
        public event Action EntryStarted;
        public event Action VoyageStarted;
        public event Action<bool> EntryFinished;
        public Transform ArrivalShip { get; private set; }
        public Quaternion ArrivalLook { get; private set; }
        ArrivalVoyage voyage, standby;
        void WarmVoyage()
        {
            var prefab = Resources.Load<ArrivalVoyage>("PearlTide/ArrivalVoyage");
            if (!prefab) return;
            standby = Instantiate(prefab);
            standby.gameObject.SetActive(false);
            var last = Office.ArriveAtHome ? catalog.startingIsland.islandId : islandController.LastIslandId;
            var origin = Array.Find(islands, i => i.definition.islandId == last) ?? islands[0];
            standby.Warm(origin.definition, islandWorld.SeaSurface);
        }

        void Awake()
        {
            var launcher = Initializing;
            launcher?.Invoke(this);
            IslandSaveSlot.Select(saveSlot);
            islands=catalog.islands.Select(definition=>new Island{definition=definition}).ToArray();
            if(islands.Length==0 || islands.Select(i=>i.definition.islandId).Distinct().Count()!=islands.Length)
                throw new InvalidOperationException("Island catalog must contain unique islands.");
            if (!islandPage.TryGetComponent<IslandUINavigation>(out var navigation))
                throw new InvalidOperationException("岛屿页面缺少导航组件。");
            islandController.islandScope.Navigation = navigation;
            islandPage.SetActive(false);
            var displayFont = IslandUIFont.Display;
            foreach(var label in GetComponentsInChildren<Text>(true))label.font=displayFont;
            // Additive launchers (the showroom) do not use the title screen.
            if (launcher != null) OpenProfile();
        }

        // Called only on the title screen, before the first island is loaded.
        internal void SelectMode(bool creative)
        {
            if (IsEntering || islandController.CurrentIsland || IsCreative == creative) return;
            ReleaseProfile();
            IsCreative = creative;
            IslandSaveSlot.Select(creative ? saveSlot + "-Creative" : saveSlot);
        }

        internal void ReleaseProfile()
        {
            if (standby) { standby.ReleaseCamera(); Destroy(standby.gameObject); standby = null; }
            if (Office != null)
            {
                Office.Changed -= SyncOwnership;
                Office.DiscardSession();
                Office = null;
            }
            globalEconomy.DiscardSession();
            foreach (var island in islands) island.owned = false;
        }

        // Merely visiting the title must not create or autosave the other profile.
        internal void OpenProfile()
        {
            if (Office != null) return;
            try
            {
                var buildings = islandController.islandScope.buildings;
                if (!buildings && islands.Any(i => !i.definition.bakedBuildings))
                    throw new InvalidOperationException("可编辑岛屿需要建筑状态管理器。");
                globalEconomy.Initialize(catalog, buildings ? buildings.WorldData : null, 50000, true, IsCreative);
                Office=new Life.IslandLife(IslandSaveSlot.Root,wallet);
                if (IsCreative) Office.OpenCreativeIslands(islands.Select(i=>i.definition.islandId));
                WarmVoyage();
                Office.Changed+=SyncOwnership;
                SyncOwnership();
            }
            catch { ReleaseProfile(); throw; }
        }
        void SyncOwnership()
        {
            foreach(var island in islands)island.owned=Office.Owns(island.definition.islandId);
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
                if(!Office.Owns(target.islandId) && !Office.Buy(target.islandId,target.purchasePrice))return;
                // Keep the menu up until we can walk or there is enough work left to show the voyage.
                var arrival = target.bakedBuildings ? null : await BuildingArrival.Prepare(islandController.islandScope.buildings,target);
                if (!this) return;
                EntryStarted?.Invoke();
                bool longLoad = arrival!=null && arrival.NeedsVoyage;
                double layoutStart = 0;
                void Report(float value)
                {
                    if (!longLoad) return;
                    if (value == IslandScopeManager.LayoutStart) layoutStart = Time.unscaledTimeAsDouble;
                    if (!voyage && value > IslandScopeManager.LayoutStart && value < IslandScopeManager.LayoutEnd)
                    {
                        float fraction = Mathf.InverseLerp(IslandScopeManager.LayoutStart, IslandScopeManager.LayoutEnd, value);
                        if (!ArrivalPolicy.ShouldSail(ArrivalPolicy.LargeLayout, Time.unscaledTimeAsDouble - layoutStart, fraction)) return;
                        if (!standby) WarmVoyage();
                        if (!standby) return;
                        voyage = standby;
                        standby = null;
                        voyage.gameObject.SetActive(true);
                        voyage.Prepare(target, Camera.main);
                        voyage.EnvironmentReady(islandWorld, arrival, Economy);
                        VoyageStarted?.Invoke();
                    }
                    if (voyage) voyage.Report(value);
                }
                if (canvas) canvas.enabled = false;
                await islandController.OpenAsync(target, () => islandPage.SetActive(true), Report, arrival);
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
                if (standby)
                {
                    standby.ReleaseCamera();
                    Destroy(standby.gameObject);
                    standby = null;
                }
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
            if(Office!=null)Office.Changed-=SyncOwnership;
        }
    }
}
