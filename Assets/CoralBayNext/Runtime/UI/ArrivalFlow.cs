using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // All screens, graphics and button events are authored in the scene.
    // Runtime only changes visibility/text. This front-end does not start the editor tools.
    public sealed class ArrivalFlow : MonoBehaviour
    {
        [Serializable] public sealed class Island
        {
            public string name;
            public bool owned;
            public int price, income, uncollected;
            public GameObject selection;
            public Text badge;
            public ArrivalIslandDefinition definition;
        }
        public GameObject homePage,mapPage,islandPage,detailPanel,settingsPanel,plansPanel;
        [NonSerialized] public Island[] islands;
        public ArrivalIslandCatalog catalog;
        public ArrivalIslandMarker markerPrefab;
        public RectTransform markerContainer;
        public Text[] walletLabels;
        public Text homeSubtitle,homeIncome,mapIncome,detailTitle,detailStatus,detailDescription,detailRate,detailIncome,islandTitle,islandRate,islandIncome;
        public Button enterButton,detailCollect,managePlans;
        public int wallet=8450;
        public ArrivalIslandWorld islandWorld;
        public IslandController islandController;
        public GlobalEconomyManager globalEconomy;
        public IslandPreviewPanel islandPreview;
        public int SelectedIndex {get;private set;}=1;
        public string CurrentPage {get;private set;}="home";
        int lastIsland=1;
        Font displayFont;
        public EconomyManager Economy=>globalEconomy?globalEconomy.Economy:null;
        public static event Action<ArrivalFlow> Configuring;
        public event Action<bool> EntryFinished;
        public bool UseInitialOwnership { get; set; } = true;
        public bool IsEntering => enteringIsland;

        void Awake()
        {
            IslandSaveSlot.Select("");
            Configuring?.Invoke(this);
            InitializeIslands();
            InitializeEconomy();
            displayFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","PingFang SC","Noto Sans CJK SC","Arial"},20);
            foreach(var label in GetComponentsInChildren<Text>(true))label.font=displayFont;
            ShowHome();
        }
        void InitializeIslands()
        {
            if(!catalog||!markerPrefab||!markerContainer)throw new InvalidOperationException("Island catalog and marker prefab are required.");
            islands=new Island[catalog.islands.Count];var ids=new System.Collections.Generic.HashSet<string>();
            for(int i=0;i<islands.Length;i++)
            {
                var d=catalog.islands[i];if(!d||string.IsNullOrWhiteSpace(d.islandId)||!ids.Add(d.islandId))throw new InvalidOperationException("Island IDs must be unique and nonempty.");
                var marker=Instantiate(markerPrefab,markerContainer);marker.name=d.islandId;marker.GetComponent<RectTransform>().anchoredPosition=d.mapPosition;marker.Bind(d,this,i);
                islands[i]=new Island{definition=d,name=d.displayName,owned=d.initiallyOwned,price=d.purchasePrice,income=d.initialIncome,uncollected=d.initialUncollected,selection=marker.selection,badge=marker.badge};
            }
            if(islands.Length==0)throw new InvalidOperationException("Island catalog is empty.");SelectedIndex=Mathf.Min(1,islands.Length-1);lastIsland=SelectedIndex;
            string lastId=islandController.LastIslandId;
            for(int i=0;i<islands.Length;i++)if(islands[i].definition.islandId==lastId&&islands[i].owned){lastIsland=i;SelectedIndex=i;break;}
        }
        void InitializeEconomy()
        {
            try
            {
                if(!globalEconomy)throw new InvalidOperationException("全局经济管理器未配置。");
                globalEconomy.Initialize(catalog,islandWorld.buildingEditor,wallet,UseInitialOwnership);
                Economy.Changed+=OnEconomyChanged;SyncEconomy();
                int previous=Array.FindIndex(islands,i=>i.owned && i.definition.islandId==islandController.LastIslandId);
                if(previous>=0)SelectedIndex=lastIsland=previous;
            }
            catch(Exception error){Debug.LogError("经济数据加载失败，未覆盖原存档："+error.Message);}
        }
        void OnEconomyChanged(){SyncEconomy();Refresh();}
        void SyncEconomy()
        {
            if(Economy==null)return;wallet=(int)Math.Min(int.MaxValue,Economy.Wallet);
            foreach(var island in islands){var account=Economy.GetIsland(island.definition.islandId);island.owned=Economy.Owns(island.definition.islandId);island.income=(int)Math.Min(int.MaxValue,Math.Floor(account.IncomePerMinute));island.uncollected=(int)Math.Min(int.MaxValue,Math.Floor(account.Unclaimed));}
        }
        void OnDestroy(){if(Economy!=null)Economy.Changed-=OnEconomyChanged;if(displayFont)Destroy(displayFont);}
        void Page(string page)
        {
            if(islandController && page!="island")islandController.Close();
            CurrentPage=page;homePage.SetActive(page=="home");mapPage.SetActive(page=="map");islandPage.SetActive(page=="island");
            settingsPanel.SetActive(false);plansPanel.SetActive(false);Refresh();
        }
        public void ShowHome(){detailPanel.SetActive(false);Page("home");}
        public void ShowMap(){detailPanel.SetActive(false);foreach(var item in islands)item.selection.SetActive(false);Page("map");}
        public void SelectIsland(int index)
        {
            if(index<0||index>=islands.Length)return;SelectedIndex=index;
            for(int i=0;i<islands.Length;i++)islands[i].selection.SetActive(i==index);
            detailPanel.SetActive(true);if(islandPreview)islandPreview.Show(islands[index].definition);Refresh();
        }
        public void CloseDetail(){detailPanel.SetActive(false);foreach(var item in islands)item.selection.SetActive(false);}
        public void TravelTo(int index)
        {
            if (enteringIsland || index < 0 || index >= islands.Length) return;
            SelectedIndex = index;
            EnterIsland();
        }

        bool enteringIsland;
        public async void EnterIsland()
        {
            if (enteringIsland || Economy == null) return;
            try
            {
                if (!islands[SelectedIndex].owned && !Economy.TryPurchase(islands[SelectedIndex].definition.islandId, DateTime.UtcNow))
                { EntryFinished?.Invoke(false); return; }
            }
            catch (Exception error) { Debug.LogException(error,this);EntryFinished?.Invoke(false);return; }
            enteringIsland = true;
            int index = SelectedIndex;
            var page = CurrentPage == "home" ? homePage : mapPage;
            string returnPage = CurrentPage == "island" ? "map" : CurrentPage;
            bool success = false;
            var group = page.GetComponent<CanvasGroup>();
            bool temporaryGroup = !group;
            if (temporaryGroup) group = page.AddComponent<CanvasGroup>();
            bool interactive = group.interactable;
            group.interactable = false;
            var label = page == homePage ? homeSubtitle : detailStatus;
            var islandControls=islandPage.GetComponent<CanvasGroup>();
            bool temporaryControls=!islandControls;
            if(temporaryControls)islandControls=islandPage.AddComponent<CanvasGroup>();
            bool controlsEnabled=islandControls.interactable;
            islandControls.interactable=false;
            try
            {
                label.text = "正在加载" + islands[index].name + "…";
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                await islandController.OpenAsync(islands[index].definition, () => Page("island"));
                lastIsland = index;
                success = true;
                enteringIsland = false;
                Refresh();
            }
            catch (OperationCanceledException) when (!this || destroyCancellationToken.IsCancellationRequested) { }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                Page(returnPage);
                label.text = "加载失败，请重试";
            }
            finally
            {
                enteringIsland = false;
                if(islandControls)
                {
                    islandControls.interactable=controlsEnabled;
                    if(temporaryControls)Destroy(islandControls);
                }
                if (group)
                {
                    group.interactable = interactive;
                    if (temporaryGroup) Destroy(group);
                }
                if(this) EntryFinished?.Invoke(success);
            }
        }
        public void ContinueEditing(){SelectedIndex=lastIsland;EnterIsland();}
        public void CollectSelected(){Collect(new[]{SelectedIndex});}
        public void CollectHome(){Collect(new[]{lastIsland});}
        public void CollectAll(){Collect(Enumerable.Range(0,islands.Length));}
        void Collect(System.Collections.Generic.IEnumerable<int> indices)
        {
            if(Economy==null)return;
            try{Economy.Collect(indices.Where(i=>islands[i].owned).Select(i=>islands[i].definition.islandId),DateTime.UtcNow);}
            catch(Exception error){Debug.LogError("领取收入失败："+error.Message);}
        }
        public void Quit(){Application.Quit();}
        void Refresh()
        {
            foreach(var label in walletLabels)label.text="集团资金   "+wallet.ToString("N0");
            long total=0;foreach(var item in islands){total+=item.uncollected;item.badge.text=item.owned?(item.uncollected>0?"待收取  "+item.uncollected.ToString("N0"):"经营中"):"未解锁  ·  "+item.price.ToString("N0");}
            if (!enteringIsland) homeSubtitle.text=islands[lastIsland].name+" · 方案 A";homeIncome.text=islands[lastIsland].uncollected.ToString("N0");mapIncome.text=total.ToString("N0");
            var selected=islands[SelectedIndex];detailTitle.text=selected.name;
            if (!enteringIsland) detailStatus.text=selected.owned?"方案 A                                      ● 经营中":"尚未拥有";
            var features=selected.definition.terrainFeatures;var environment=selected.definition.environmentPrefab;var manager=environment?environment.GetComponent<IslandEnvironmentManager>():null;var profile=!manager&&environment?environment.GetComponentInChildren<IslandNatureProfile>(true):null;var sites=manager?manager.GetFishSchools():profile?profile.GetSites():Array.Empty<NatureDiscoveryPoint>();
            var terrain=features!=null&&features.Length>0?string.Join(" · ",features):"海岛 · 浅海";
            var wildlife=sites!=null&&sites.Length>0?string.Join(" · ",sites.Where(s=>s!=null).Select(s=>s.displayName).Distinct()):"暂无记录";
            detailDescription.text="地形特色     "+terrain+"\n\n海洋生态     "+wildlife+(selected.owned?"\n\n生态位置需要亲自探索":"\n\n岛屿价格     "+selected.price.ToString("N0")+"\n\n具体分布需要购买后探索");
            detailRate.text=selected.owned?"净收益                    +"+selected.income+" / 分钟":"净收益                    —";
            detailIncome.text=selected.uncollected.ToString("N0");enterButton.interactable=Economy!=null && (selected.owned||Economy.Wallet>=selected.price);enterButton.GetComponentInChildren<Text>(true).text=selected.owned?"进入岛屿":"购买并登岛";managePlans.interactable=selected.owned;detailCollect.interactable=selected.owned&&selected.uncollected>0;
            islandTitle.text=selected.name+(enteringIsland?"   |   正在加载岛屿…":"   |   方案 A · 度假");islandRate.text="净收益  +"+selected.income+" / 分钟";islandIncome.text="待收取  "+selected.uncollected.ToString("N0");
        }
    }
}
