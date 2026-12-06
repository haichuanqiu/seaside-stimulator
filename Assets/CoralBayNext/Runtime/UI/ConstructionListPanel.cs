using System;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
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
        EconomyManager economy;
        string lastSignature;
        void Start()
        {
            close.onClick.AddListener(Close);rowTemplate.gameObject.SetActive(false);
            economy=globalEconomy?globalEconomy.Economy:null;if(economy!=null)economy.Changed+=OnChanged;
            if(pause)pause.onClick.AddListener(TogglePause);UpdatePause();
            panel.SetActive(false);
        }
        void OnEnable(){if(panel)panel.SetActive(false);}
        void OnDisable(){if(panel)panel.SetActive(false);}
        void OnDestroy(){if(economy!=null)economy.Changed-=OnChanged;}
        public void Toggle(){if(panel.activeSelf)Close();else{panel.SetActive(true);lastSignature=null;Refresh();}}
        void Close()=>panel.SetActive(false);
        void OnChanged(){UpdatePause();if(panel&&panel.activeSelf)Refresh();}
        void TogglePause(){if(economy==null)return;try{economy.SetConstructionPaused(!economy.ConstructionPaused,DateTime.UtcNow);}catch(Exception error){Debug.LogError("切换待建暂停状态失败："+error.Message);}}
        void UpdatePause(){if(pauseLabel)pauseLabel.text=economy!=null&&economy.ConstructionPaused?"继续建造":"暂停建造";}
        private void Refresh()
        {
            if (economy == null)
            {
                count.gameObject.SetActive(true);
                count.text = "暂时无法读取待建清单";
                empty.SetActive(false);
                return;
            }
            ConstructionEntry[] pendingBuildings = economy.PendingBuildings;
            StringBuilder stringBuilder = new StringBuilder();
            ConstructionEntry[] array = pendingBuildings;
            foreach (ConstructionEntry constructionEntry in array)
            {
                stringBuilder.Append(constructionEntry.islandId).Append('/').Append(constructionEntry.nodeId)
                    .Append('/')
                    .Append(constructionEntry.price)
                    .Append(';');
            }
            if (lastSignature == stringBuilder.ToString())
            {
                return;
            }
            lastSignature = stringBuilder.ToString();
            RectTransform rectTransform = (RectTransform)panel.transform;
            float num = Mathf.Min(590, (pendingBuildings.Length == 0) ? 212 : (153 + pendingBuildings.Length * 110));
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, num);
            ((RectTransform)content.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, num - 149f);
            RectTransform rectTransform2 = (RectTransform)empty.transform;
            rectTransform2.anchoredPosition = new Vector2(rectTransform2.anchoredPosition.x, -74f);
            foreach (Transform item in content)
            {
                if (item != rowTemplate.transform)
                {
                    item.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }
            count.gameObject.SetActive(pendingBuildings.Length != 0);
            count.text = "待建 " + pendingBuildings.Length + " 项";
            empty.SetActive(pendingBuildings.Length == 0);
            foreach (ConstructionEntry entry in pendingBuildings)
            {
                ConstructionListRow constructionListRow = UnityEngine.Object.Instantiate(rowTemplate, content);
                constructionListRow.gameObject.SetActive(true);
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
        }
    }
}
