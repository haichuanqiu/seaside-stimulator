using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class IslandChartView : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IDragHandler, IScrollHandler
    {
        public enum Access { Owned, ForSale, TooExpensive, Locked }
        const float TableScale=.01f;
        [SerializeField] Color enabledLabel=new Color32(249,235,205,255), disabledLabel=new Color32(185,202,207,255);
        const float ViewPitch=43f;
        [SerializeField] GameObject tablePrefab;
        ArrivalFlow flow;
        [SerializeField] RectTransform paper, viewport;
        [SerializeField] Text wallet, nameLabel, description, price, actionLabel, heading;
        [SerializeField] Button travel, close;
        [SerializeField] Button preview, backFromPreview;
        [SerializeField] GameObject previewPanel;
        [SerializeField] RawImage previewPhoto;
        [SerializeField] Text previewTitle;
        GameObject chartTable;
        Camera chartCamera;
        IslandChartGraphic chart;
        Text[] labels;
        Access[] access;
        Func<ArrivalFlow.Island,bool> unlocked;
        RenderTexture target;
        int selected=-1;
        Action<int> visit;
        Vector2 pan;
        float zoom;
        bool dragged, busy;
        [SerializeField] Button foldButton;
        [SerializeField] Text labelTemplate;
        public void Bind(ArrivalFlow owner, Action<int> travelTo, Action dismiss,
            Func<ArrivalFlow.Island,bool> canUnlock)
        {
            flow=owner;
            visit=travelTo;
            unlocked=canUnlock;
            close.onClick.AddListener(()=>dismiss());
            foldButton.onClick.AddListener(()=>Select(-1));
            preview.onClick.AddListener(OpenPreview);
            backFromPreview.onClick.AddListener(()=>ClosePreview());
            travel.onClick.AddListener(()=>{if(!busy&&selected>=0)visit(selected);});
            chartTable=Instantiate(tablePrefab);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(chartTable,gameObject.scene);
            chartCamera=chartTable.GetComponentInChildren<Camera>(true);
            chart=chartTable.GetComponentInChildren<IslandChartGraphic>(true);
            access=new Access[flow.islands.Length];
            chart.Bind(flow,access);
            labels=new Text[access.Length];
            for(int i=0;i<labels.Length;i++)
            {
                labels[i]=Instantiate(labelTemplate,viewport,false);
                labels[i].gameObject.SetActive(true);
            }
            chartTable.SetActive(false);
        }
        public void Open(bool showBack)
        {
            close.gameObject.SetActive(showBack);zoom=3.55f;pan=Vector2.zero;busy=false;
            gameObject.SetActive(true);Select(-1);UpdateCamera();
        }
        public void SetBusy() {busy=true;travel.interactable=false;heading.text="海船正在靠岸…";close.interactable=false;}
        public void ShowError(string reason){busy=false;heading.text=reason;close.interactable=true;Refresh();}
        public void Hide()=>gameObject.SetActive(false);
        void OnEnable(){if(chartTable)chartTable.SetActive(true);if(flow?.Economy!=null)flow.Economy.Changed+=Refresh;}
        void OnDisable(){if(flow?.Economy!=null)flow.Economy.Changed-=Refresh;if(chartTable)chartTable.SetActive(false);}
        void OnDestroy(){if(chartTable)Destroy(chartTable);if(target){target.Release();Destroy(target);}}
        void LateUpdate()
        {
            if(!viewport)return;
            if(!target||target.width!=Mathf.Max(1,Screen.width)||target.height!=Mathf.Max(1,Screen.height)) UpdateCamera();
            PositionLabels();
        }
        void UpdateCamera()
        {
            int w=Mathf.Max(1,Screen.width),h=Mathf.Max(1,Screen.height);
            if(!target||target.width!=w||target.height!=h)
            {
                if(target){chartCamera.targetTexture=null;target.Release();Destroy(target);}
                target=new RenderTexture(w,h,16){name="Island chart"};target.Create();chartCamera.targetTexture=target;
                viewport.GetComponent<RawImage>().texture=target;
            }
            var aim=chartTable.transform.position+new Vector3(pan.x,0,pan.y);
            var rotation=Quaternion.Euler(ViewPitch,0,0);
            float halfHeight=zoom*Mathf.Max(1,1.5f/chartCamera.aspect);
            float distance=halfHeight/Mathf.Tan(.5f*chartCamera.fieldOfView*Mathf.Deg2Rad);
            chartCamera.transform.SetPositionAndRotation(aim-rotation*Vector3.forward*distance,rotation);
        }
        void PositionLabels()
        {
            for(int i=0;i<labels.Length;i++)
            {
                var d=flow.islands[i].definition;
                var foot=IslandChartGraphic.Center(d)-Vector2.up*(d.chartRadius*1.14f+5);
                var uv=chartCamera.WorldToViewportPoint(chartTable.transform.TransformPoint(foot));
                var label=labels[i];
                label.enabled=uv.z>0&&uv.x>=0&&uv.x<=1&&uv.y>=0&&uv.y<=1;
                if(label.enabled)label.rectTransform.anchoredPosition=Vector2.Scale(uv,viewport.rect.size);
            }
        }
        void Select(int index)
        {
            ClosePreview();
            selected=index;chart.selected=index;chart.Refresh();paper.gameObject.SetActive(index>=0);
            close.interactable=true;heading.text="群岛海图";Refresh();
        }
        void Refresh()
        {
            if(!wallet)return;
            wallet.text="资金   "+(flow.Economy?.Wallet??0).ToString("N0");
            for(int i=0;i<access.Length;i++)
            {
                var island=flow.islands[i];
                var state=AccessFor(island);
                if(access[i]!=state){access[i]=state;chart.Refresh();}
                string status=state switch { Access.Owned=>"已拥有", Access.ForSale=>"可购买", Access.TooExpensive=>"资金不足", _=>"未开放" };
                bool enabled=CanTravel(state);
                var label=labels[i];
                label.color=enabled?enabledLabel:disabledLabel;
                label.text=$"<b>{island.name}</b>\n<size=14>{status}</size>";
            }
            if(selected<0)return;
            var item=flow.islands[selected];
            preview.interactable=!busy && item.definition.chartPreview;
            var account=flow.Economy.GetIsland(item.definition.islandId);
            nameLabel.text=item.name;description.text=string.Join("  ·  ",item.definition.terrainFeatures)+"\n\n"+item.definition.chartNote;
            price.text=item.owned?"已拥有    ·    累计预订 "+account.Bookings.ToString("N0"):item.price.ToString("N0")+"  贝币";
            var selectedAccess=access[selected];
            actionLabel.text=selectedAccess switch {Access.Owned=>"前往岛屿",Access.ForSale=>"购买并登岛",Access.TooExpensive=>"资金不足",_=>"尚未开放"};
            travel.interactable=!busy&&CanTravel(selectedAccess);
        }
        void OpenPreview()
        {
            if (busy || selected < 0) return;
            var island=flow.islands[selected];
            if (!island.definition.chartPreview) return;
            previewTitle.text=island.name;
            previewPhoto.texture=island.definition.chartPreview;
            previewPanel.SetActive(true);
        }

        public bool ClosePreview()
        {
            if (!previewPanel.activeSelf) return false;
            previewPanel.SetActive(false);
            previewPhoto.texture=null;
            return true;
        }

        Access AccessFor(ArrivalFlow.Island item)
        {
            if(!item.owned && (flow.Economy==null || flow.Economy.Wallet<item.price))return Access.TooExpensive;
            if(unlocked!=null&&!unlocked(item))return Access.Locked;
            return item.owned?Access.Owned:Access.ForSale;
        }
        internal static bool CanTravel(Access state)=>state==Access.Owned||state==Access.ForSale;
        bool TryChartPoint(Vector2 screen,Camera eventCamera,out Vector2 point)
        {
            point=default;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport,screen,eventCamera,out var local))return false;
            var bounds=viewport.rect;
            var uv=UnityEngine.Rect.PointToNormalized(bounds,local);
            // Intersect in table-relative metres. Inverting world-space near-plane points at
            // the atlas's distant rendering origin loses enough precision to make wheel zoom drift.
            float slope=Mathf.Tan(.5f*chartCamera.fieldOfView*Mathf.Deg2Rad);
            var direction=chartCamera.transform.rotation*new Vector3((2*uv.x-1)*chartCamera.aspect*slope,(2*uv.y-1)*slope,1);
            var origin=chartCamera.transform.position-chartTable.transform.position;
            if(direction.y>=-.0001f)return false;
            var hit=origin-direction*(origin.y/direction.y);
            point=new Vector2(hit.x,hit.z)/TableScale;
            return true;
        }
        void MoveFocus(Vector2 chartDelta)
        {
            pan+=chartDelta*TableScale;
            pan.x=Mathf.Clamp(pan.x,-6,6);pan.y=Mathf.Clamp(pan.y,-4,4);
            UpdateCamera();
        }
        bool OnMap(PointerEventData e)=>!busy && e.pointerCurrentRaycast.gameObject==viewport.gameObject;
        public void OnPointerDown(PointerEventData e){dragged=false;}
        public void OnDrag(PointerEventData e)
        {
            if(!OnMap(e))return;
            dragged=true;
            if(TryChartPoint(e.position-e.delta,e.pressEventCamera,out var previous) && TryChartPoint(e.position,e.pressEventCamera,out var current))
                MoveFocus(previous-current);
        }
        public void OnScroll(PointerEventData e)
        {
            if(!OnMap(e)||!TryChartPoint(e.position,e.enterEventCamera,out var before))return;
            zoom=Mathf.Clamp(zoom*Mathf.Pow(.86f,e.scrollDelta.y),1.65f,5.5f);UpdateCamera();
            if(TryChartPoint(e.position,e.enterEventCamera,out var after))MoveFocus(before-after);
        }
        public void OnPointerClick(PointerEventData e)
        {
            if(dragged){dragged=false;return;}
            if(!OnMap(e)||!TryChartPoint(e.position,e.pressEventCamera,out var point))return;
            int nearest=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<flow.islands.Length;i++)
            {
                var d=flow.islands[i].definition;var delta=point-IslandChartGraphic.Center(d);delta.x/=1.5f;
                float r=delta.magnitude;
                bool overLabel=labels[i].enabled&&RectTransformUtility.RectangleContainsScreenPoint(labels[i].rectTransform,e.position,e.pressEventCamera);
                if((r<d.chartRadius*1.48f||overLabel)&&r<distance){nearest=i;distance=r;}
            }
            Select(nearest);
        }
    }
}
