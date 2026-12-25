using PearlTide.Simulation;
using UnityEngine.SceneManagement;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PearlTide.Presentation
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
        FerryPrint illustration;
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
        public void Bind(ArrivalFlow owner, Action<int> travelTo, Action dismiss, Func<ArrivalFlow.Island, bool> canUnlock)
        {
            flow = owner;
            illustration=GetComponent<FerryPrint>();
            visit = travelTo;
            unlocked = canUnlock;
            close.onClick.AddListener(delegate
            {
                dismiss();
            });
            foldButton.onClick.AddListener(delegate
            {
                Select(-1);
            });
            preview.onClick.AddListener(OpenPreview);
            backFromPreview.onClick.AddListener(delegate
            {
                ClosePreview();
            });
            travel.onClick.AddListener(delegate
            {
                if (!busy && selected >= 0)
                {
                    visit(selected);
                }
            });
            BuildActionIcon.Bind(preview, BuildActionIcon.Action.Pin);
            chartTable = UnityEngine.Object.Instantiate(tablePrefab);
            SceneManager.MoveGameObjectToScene(chartTable, gameObject.scene);
            chartCamera = chartTable.GetComponentInChildren<Camera>(true);
            chart = chartTable.GetComponentInChildren<IslandChartGraphic>(true);
            access = new Access[flow.islands.Length];
            chart.Bind(flow, access);
            labels = new Text[access.Length];
            statusMarks = new Image[access.Length];
            ownedStamp = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Done);
            saleStamp = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Coin);
            lockedStamp = BuildActionIcon.SpriteFor(BuildActionIcon.Action.Lock);
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i] = UnityEngine.Object.Instantiate(labelTemplate, viewport, false);
                labels[i].gameObject.SetActive(true);
                statusMarks[i] = BuildActionIcon.Stamp(labels[i].transform, "Island status", Vector2.one * 0.5f, Vector2.zero, 18f);
            }
            chartTable.SetActive(false);
        }
        public void Open(bool showBack)
        {
            close.gameObject.SetActive(showBack);zoom=3.76f;pan=Vector2.zero;busy=false;
            gameObject.SetActive(true);Select(-1);UpdateCamera();
        }
        public void SetBusy() {busy=true;travel.interactable=false;heading.text=GameText.Get("IslandChartView.SetBusy");close.interactable=false;}
        public void ShowError(string reason){busy=false;heading.text=reason;close.interactable=true;Refresh();}
        public void Hide()=>gameObject.SetActive(false);
        void OnEnable(){if(chartTable)chartTable.SetActive(true);if(flow?.Office!=null)flow.Office.Changed+=Refresh;}
        void OnDisable(){if(flow?.Office!=null)flow.Office.Changed-=Refresh;if(chartTable)chartTable.SetActive(false);}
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
        private void PositionLabels()
        {
            for (int i = 0; i < labels.Length; i++)
            {
                ArrivalIslandDefinition definition = flow.islands[i].definition;
                Vector2 vector = IslandChartGraphic.Center(definition) - Vector2.up * (definition.chartRadius * 1.14f + 5f);
                Vector3 vector2 = chartCamera.WorldToViewportPoint(chartTable.transform.TransformPoint(vector));
                Text text = labels[i];
                if(illustration&&i<illustration.mounts.Length)
                {
                    var center=chartCamera.WorldToViewportPoint(chartTable.transform.TransformPoint(IslandChartGraphic.Center(definition)));
                    illustration.Place(i,center,definition.islandId,zoom,i==selected);
                    text.enabled=false;statusMarks[i].enabled=false;continue;
                }
                text.enabled = vector2.z > 0f && vector2.x >= 0f && vector2.x <= 1f && vector2.y >= 0f && vector2.y <= 1f;
                statusMarks[i].enabled = text.enabled;
                if (text.enabled)
                {
                    text.rectTransform.anchoredPosition = Vector2.Scale((Vector2)vector2, viewport.rect.size);
                }
            }
        }
        void Select(int index)
        {
            ClosePreview();
            selected=index;chart.selected=index;chart.Refresh();paper.gameObject.SetActive(index>=0);
            close.interactable=true;heading.text=GameText.Get("ui.chart");Refresh();
        }
        private void Refresh()
        {
            if (!wallet)
            {
                return;
            }
            wallet.text = GameText.Get("IslandChartView.Refresh") + (flow.Office?.Wallet ?? 0).ToString("N0");
            for (int i = 0; i < this.access.Length; i++)
            {
                ArrivalFlow.Island island = flow.islands[i];
                Access access = AccessFor(island);
                if (this.access[i] != access)
                {
                    this.access[i] = access;
                    chart.Refresh();
                }
                if(illustration&&i<illustration.mounts.Length)illustration.Refresh(i,island,i==selected);
                bool flag = CanTravel(access);
                Text text = labels[i];
                text.color = (flag ? enabledLabel : disabledLabel);
                text.text = "<b>" + island.name + "</b>";
                Image image = statusMarks[i];
                image.sprite = access switch
                {
                    Access.Locked => lockedStamp,
                    Access.Owned => ownedStamp,
                    _ => saleStamp,
                };
                image.color = (flag ? Color.white : disabledLabel);
                image.rectTransform.anchoredPosition = new Vector2((0f - text.preferredWidth) * 0.5f - 13f, 0f);
            }
            if (selected >= 0)
            {
                ArrivalFlow.Island island2 = flow.islands[selected];
                preview.interactable = !busy && (bool)island2.definition.chartPreview;
                var island3 = flow.Office.At(island2.definition.islandId);
                nameLabel.text = island2.name;
                description.text = string.Join("  ·  ", island2.definition.terrainFeatures) + "\n\n" + island2.definition.chartNote;
                price.text = (island2.owned ? (GameText.Get("IslandChartView.Refresh.2") + island3.bookings.ToString("N0")) : (island2.price.ToString("N0") + GameText.Get("IslandChartView.Refresh.3")));
                Access access2 = this.access[selected];
                actionLabel.text = access2 switch
                {
                    Access.Owned => GameText.Get("IslandChartView.Refresh.4"),
                    Access.ForSale => GameText.Get("IslandChartView.Refresh.5"),
                    Access.TooExpensive => GameText.Get("IslandChartView.Refresh.6"),
                    _ => GameText.Get("IslandChartView.Refresh.7"),
                };
                travel.interactable = !busy && CanTravel(access2);
            }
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
            if(!item.owned && (flow.Office==null || flow.Office.Wallet<item.price))return Access.TooExpensive;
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
                if(illustration&&i<illustration.mounts.Length)
                {
                    var stamp=illustration.mounts[i];
                    overLabel=stamp.gameObject.activeInHierarchy&&(RectTransformUtility.RectangleContainsScreenPoint(illustration.islands[i].rectTransform,e.position,e.pressEventCamera)||RectTransformUtility.RectangleContainsScreenPoint(illustration.tickets[i].rectTransform,e.position,e.pressEventCamera));
                }
                if((r<d.chartRadius*1.48f||overLabel)&&r<distance){nearest=i;distance=r;}
            }
            Select(nearest);
        }
        private Image[] statusMarks;

        private Sprite ownedStamp;

        private Sprite saleStamp;

        private Sprite lockedStamp;
    }
}
