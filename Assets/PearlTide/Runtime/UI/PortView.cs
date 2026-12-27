using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace PearlTide.Presentation
{
    public sealed class PortView : MonoBehaviour
    {
        public GameObject gallery, houseStrip;
        public Button homeTab, remodelTab, enterTab, wallsTab, houseBack;
        public Slider vineRadius, vineStrength;
        public Text vineBrushSize, vineBrushStrength;
        public Button houseTurn, houseRemove, houseUndo, houseRedo, galleryClose;
        public RectTransform toolDock;
        public Button[] toolActions;
        public Button toolPlus;

        // Reserve the catalogue's height even when the shelf is hidden.
        public void PositionHouseCommands()
        {
            const float redoY=206f;
            const float step=64f;
            const float gap=22f;
            Place(houseRedo,redoY);
            Place(houseUndo,redoY+step);
            Place(houseRemove,redoY+2*step+gap);
            Place(houseTurn,redoY+3*step+gap);

            static void Place(Button button,float y)
            {
                ((RectTransform)button.transform).anchoredPosition=new Vector2(-51,y);
            }
        }
        public ScrollRect itemScroll;
        public Text[] itemKeys;
        public Button[] categories,goods;
        public Image[] thumbnails;
        public Text[] captions;
        public Button slideLeft,slideRight;

        public GameObject tray, journal;
        public Button[] parents, plugs, offspring;
        public Image[] strains, outputs;
        public Text[] cells;
        public Text recipe, instructions;
        public Button backToBook, useCoral;
        public Texture2D subjects, workshop;
        public GameObject title, field, task, bubble, bench, shelf, full, detail, nursery;
        public Text taskName, taskHint, place, funds, bubbleLabel, cost, focus, summary, fullTip, nextHint;
        public Button returnToBeach, workTickets, resume, map, minimize, undo, redo, cabinet, commit, advancedBack, prompt, quitTask;
        public Button normalMode, creativeMode;
        internal void BindModes(ArrivalFlow flow)
        {
            if(!normalMode || !creativeMode)return;
            void Select(bool creative)
            {
                if(!title.activeInHierarchy || flow.IsEntering || flow.islandController.CurrentIsland ||
                    title.GetComponent<TitleSaveReset>().dialog.activeSelf)return;
                flow.SelectMode(creative);
                Refresh();
            }
            void Refresh()
            {
                PaintMode(normalMode,!flow.IsCreative);
                PaintMode(creativeMode,flow.IsCreative);
            }
            void PaintMode(Button tab,bool active)
            {
                tab.image.color=active ? new Color32(21,83,80,255) : new Color32(255,245,217,255);
                tab.GetComponentInChildren<Text>(true).color=active ? new Color32(255,245,217,255) : new Color32(21,83,80,255);
            }
            normalMode.onClick.AddListener(()=>Select(false));
            creativeMode.onClick.AddListener(()=>Select(true));
            Refresh();
        }
        public Button[] actions, belt, samples;
        public Text[] verbs;
        public RawImage[] drawings;
        public RawImage subject, sticker, wish, stamp;
        public Image progress, clock, growth;
        public RectTransform target;
        public Image[] specimens;
        public static void Paint(RawImage art,int n)
        {
            const float pad=.0018f;
            art.uvRect=new Rect(n%4*.25f+pad,(3-n/4)*.25f+pad,.25f-2*pad,.25f-2*pad);
        }
        public void Callout(int i,int icon,string label,bool enabled=true)
        {
            actions[i].gameObject.SetActive(label!=null);
            verbs[i].text=label;
            drawings[i].texture=icon<16?subjects:workshop;
            Paint(drawings[i],icon%16);
            actions[i].interactable=enabled;
        }
        public void HideActions(int from)
        {
            for(int i=from;i<actions.Length;i++) actions[i].gameObject.SetActive(false);
            var rt=(RectTransform)shelf.transform;
            float step=Mathf.Min(67,(bench.GetComponent<RectTransform>().rect.height-194)/Mathf.Max(1,from));
            rt.sizeDelta=new Vector2(164,step*from);
            for(int i=0;i<from;i++)
            {
                var tile=(RectTransform)actions[i].transform;
                tile.sizeDelta=new Vector2(148,Mathf.Min(52,step-6));
                tile.anchoredPosition=new Vector2(0,((from-1)*.5f-i)*step);
            }
        }
        internal void Locate(Camera camera,Vector3 point)
        {
            var v=camera.WorldToViewportPoint(point);
            if(v.z<0){v.x=v.x<.5f?1:0;v.y=.5f;}
            target.anchorMin=target.anchorMax=new Vector2(Mathf.Clamp(v.x,.1f,.90f),Mathf.Clamp(v.y,.2f,.78f));
        }
    }
}
