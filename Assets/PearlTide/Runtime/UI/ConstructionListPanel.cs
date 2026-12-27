using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace PearlTide.Presentation
{
    public sealed class ConstructionListPanel : MonoBehaviour
    {
        public GlobalEconomyManager globalEconomy;
        public IslandBuildingEditor buildings;
        public ArrivalIslandCatalog islands;
        public Button close,pause;
        public Text pauseLabel;
        public GameObject panel,empty;
        public Text count;
        public Transform content;
        public ConstructionListRow rowTemplate;
        EconomyManager economy=>globalEconomy?globalEconomy.Economy:null;
        readonly ReusableRows<ConstructionListRow> rows = new();
        int lastRevision = -1;
        void Start()
        {
            close.onClick.AddListener(Close);rowTemplate.gameObject.SetActive(false);
            if(globalEconomy)globalEconomy.Changed+=OnChanged;
            if(pause)pause.onClick.AddListener(TogglePause);UpdatePause();
            panel.SetActive(false);
        }
        void OnEnable(){if(panel)panel.SetActive(false);}
        void OnDisable(){if(panel)panel.SetActive(false);}
        void OnDestroy(){if(globalEconomy)globalEconomy.Changed-=OnChanged;}
        public void Toggle(){if(panel.activeSelf)Close();else{panel.SetActive(true);Refresh();}}
        void Close()=>panel.SetActive(false);
        void OnChanged(){if(panel && panel.activeSelf) Refresh();}
        void TogglePause(){if(economy==null)return;try{economy.SetConstructionPaused(!economy.ConstructionPaused,DateTime.UtcNow);}catch(Exception error){Debug.LogError("切换待建暂停状态失败："+error.Message);}}
        void UpdatePause(){if(pauseLabel)pauseLabel.text=economy!=null&&economy.ConstructionPaused?GameText.Get("ConstructionListPanel.UpdatePause"):GameText.Get("ui.pause");}
        private void Refresh()
        {
            if (economy == null)
            {
                count.gameObject.SetActive(true);
                count.text = GameText.Get("ConstructionListPanel.Refresh");
                empty.SetActive(false);
                return;
            }
            if (lastRevision == economy.FinancialRevision) return;
            UpdatePause();
            var pendingBuildings = economy.PendingBuildings;
            RectTransform rectTransform = (RectTransform)panel.transform;
            float num = Mathf.Min(590, (pendingBuildings.Length == 0) ? 212 : (153 + pendingBuildings.Length * 110));
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, num);
            ((RectTransform)content.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, num - 149f);
            RectTransform rectTransform2 = (RectTransform)empty.transform;
            rectTransform2.anchoredPosition = new Vector2(rectTransform2.anchoredPosition.x, -74f);
            rows.Begin();
            count.gameObject.SetActive(pendingBuildings.Length != 0);
            count.text = GameText.Get("ConstructionListPanel.Refresh.2") + pendingBuildings.Length + GameText.Get("ConstructionListPanel.Refresh.3");
            empty.SetActive(pendingBuildings.Length == 0);
            foreach (var entry in pendingBuildings)
            {
                var constructionListRow = rows.Next(rowTemplate, content);
                BuildingDefinition buildingDefinition = buildings.FindDefinition(entry.definitionId);
                ArrivalIslandDefinition arrivalIslandDefinition = islands.islands.FirstOrDefault((ArrivalIslandDefinition x) => (bool)x && x.islandId == entry.islandId);
                constructionListRow.title.text = buildingDefinition ? buildingDefinition.displayName : entry.definitionId;
                constructionListRow.detail.text = (arrivalIslandDefinition ? arrivalIslandDefinition.displayName : "");
                constructionListRow.price.text = entry.price.ToString("N0");
                constructionListRow.icon.sprite = (((bool)buildingDefinition && (bool)buildingDefinition.icon) ? buildingDefinition.icon : BuildActionIcon.SpriteFor(BuildActionIcon.Action.House));
                constructionListRow.icon.enabled = constructionListRow.icon.sprite;
                if ((bool)constructionListRow.iconFallback)
                {
                    constructionListRow.iconFallback.SetActive(false);
                }
            }
            rows.Finish();
            lastRevision = economy.FinancialRevision;
        }
    }
}
