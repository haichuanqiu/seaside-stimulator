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
        public Button open,close,pause;
        public Text pauseLabel;
        public GameObject panel,empty;
        public Text count;
        public Transform content;
        public ConstructionListRow rowTemplate;
        EconomyManager economy;
        string lastSignature;
        void Start()
        {
            open.onClick.AddListener(Toggle);close.onClick.AddListener(Close);rowTemplate.gameObject.SetActive(false);
            economy=globalEconomy?globalEconomy.Economy:null;if(economy!=null)economy.Changed+=OnChanged;
            if(pause)pause.onClick.AddListener(TogglePause);UpdatePause();
            panel.SetActive(false);
        }
        void OnEnable(){if(panel)panel.SetActive(false);}
        void OnDisable(){if(panel)panel.SetActive(false);}
        void OnDestroy(){if(economy!=null)economy.Changed-=OnChanged;}
        void Toggle(){if(panel.activeSelf)Close();else{panel.SetActive(true);lastSignature=null;Refresh();}}
        void Close()=>panel.SetActive(false);
        void OnChanged(){UpdatePause();if(panel&&panel.activeSelf)Refresh();}
        void TogglePause(){if(economy==null)return;try{economy.SetConstructionPaused(!economy.ConstructionPaused,DateTime.UtcNow);}catch(Exception error){Debug.LogError("切换待建暂停状态失败："+error.Message);}}
        void UpdatePause(){if(pauseLabel)pauseLabel.text=economy!=null&&economy.ConstructionPaused?"继续建造":"暂停建造";}
        void Refresh()
        {
            if(economy==null){count.text="经济系统不可用";empty.SetActive(true);return;}
            var entries=economy.PendingBuildings;
            var signature=new StringBuilder();foreach(var e in entries)signature.Append(e.islandId).Append('/').Append(e.nodeId).Append('/').Append(e.price).Append(';');
            if(lastSignature==signature.ToString())return;lastSignature=signature.ToString();
            foreach(Transform child in content)if(child!=rowTemplate.transform){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            count.text="待建 "+entries.Length+" 项";empty.SetActive(entries.Length==0);
            for(int i=0;i<entries.Length;i++)
            {
                var entry=entries[i];var row=Instantiate(rowTemplate,content);row.gameObject.SetActive(true);
                var definition=buildings.FindDefinition(entry.definitionId);var island=islands.islands.FirstOrDefault(x=>x&&x.islandId==entry.islandId);
                row.title.text=entry.name;row.detail.text=(island?island.displayName:entry.islandId)+(i==0?"  ·  队首":"  ·  排队中");row.price.text=entry.price.ToString("N0");
                row.icon.sprite=definition?definition.icon:null;row.icon.enabled=row.icon.sprite;
                if(row.iconFallback)row.iconFallback.SetActive(!row.icon.sprite);
            }
        }
    }
}
