using System;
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
        public int SelectedIndex {get;private set;}=1;
        public string CurrentPage {get;private set;}="home";
        int lastIsland=1;
        Font displayFont;
        void Awake()
        {
            InitializeIslands();
            displayFont=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei UI","Microsoft YaHei","Arial"},20);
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
        void OnDestroy(){if(displayFont)Destroy(displayFont);}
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
            detailPanel.SetActive(true);Refresh();
        }
        public void CloseDetail(){detailPanel.SetActive(false);foreach(var item in islands)item.selection.SetActive(false);}
        public void EnterIsland()
        {
            if(!islands[SelectedIndex].owned)return;
            islandController.Open(islands[SelectedIndex].definition);
            lastIsland=SelectedIndex;Page("island");
        }
        public void ContinueEditing(){SelectedIndex=lastIsland;EnterIsland();}
        public void CollectSelected(){Collect(SelectedIndex);Refresh();}
        public void CollectHome(){Collect(lastIsland);Refresh();}
        public void CollectAll(){for(int i=0;i<islands.Length;i++)Collect(i);Refresh();}
        void Collect(int index){if(!islands[index].owned)return;wallet+=islands[index].uncollected;islands[index].uncollected=0;}
        public void Quit(){Application.Quit();}
        void Refresh()
        {
            foreach(var label in walletLabels)label.text="集团资金   "+wallet.ToString("N0");
            int total=0;foreach(var item in islands){total+=item.uncollected;item.badge.text=item.owned?(item.uncollected>0?"待收取  "+item.uncollected.ToString("N0"):"经营中"):"未解锁  ·  "+item.price.ToString("N0");}
            homeSubtitle.text=islands[lastIsland].name+" · 方案 A";homeIncome.text=islands[lastIsland].uncollected.ToString("N0");mapIncome.text=total.ToString("N0");
            var selected=islands[SelectedIndex];detailTitle.text=selected.name;
            detailStatus.text=selected.owned?"方案 A                                      ● 经营中":"尚未拥有";
            detailDescription.text=selected.owned?"经营定位     高端 · 私密度假\n\n特色灵感     6 / 10 已完成\n\n自然特色     宁静海湾 · 椰树 · 日落海景":"这座岛屿尚未解锁。\n\n岛屿价格     "+selected.price.ToString("N0");
            detailRate.text=selected.owned?"净收益                    +"+selected.income+" / 分钟":"净收益                    —";
            detailIncome.text=selected.uncollected.ToString("N0");enterButton.interactable=selected.owned;managePlans.interactable=selected.owned;detailCollect.interactable=selected.owned&&selected.uncollected>0;
            islandTitle.text=selected.name+"   |   方案 A · 度假";islandRate.text="净收益  +"+selected.income+" / 分钟";islandIncome.text="待收取  "+selected.uncollected.ToString("N0");
        }
    }
}
