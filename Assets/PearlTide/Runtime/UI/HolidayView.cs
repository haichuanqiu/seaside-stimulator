using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    // Authored in the PearlTide scene. No visual tree construction during play.
    public sealed class HolidayView : MonoBehaviour
    {
        public PortView port;
        public GameObject book;
        public GameObject notice;
        public Text noticeTitle, noticeBody;
        public Button badge, close, primary, extra, grid;
        public Text hint, caption, headline, body, action, other, wallet, gridText, byline, foot, artworkTitle;
        public Image art;
        public Button[] tabs;
        public Sprite[] illustrations;
        public GameObject[] reefs;
        public ParticleSystem glitter;
        public Material tide, strand;
        public void SetPage(int selected)
        {
            for(int i=0;i<tabs.Length;i++)
            {
                var ink=new Color32(29,69,66,255);
                var cream=new Color32(250,240,213,255);
                tabs[i].image.color=i==selected?ink:cream;
                tabs[i].GetComponentInChildren<Text>().color=i==selected?cream:ink;
            }
        }
        void Awake()
        {
            foreach(var t in GetComponentsInChildren<Text>(true)) t.font=IslandUIFont.Display;
        }
        public void Show(string title,string detail,string note,int icon,string label,string main,string alt=null)
        {
            bool gardening=icon>=5 && icon<=8 && port.nursery.activeSelf;
            port.wish.gameObject.SetActive(!gardening);
            art.gameObject.SetActive(gardening);
            PortView.Paint(port.wish,new[]{2,3,14,6,0,2,1,9,10,12}[icon]);
            headline.text=title;body.text=detail;foot.text=note;
            art.sprite=illustrations[icon];art.color=icon==2?new Color32(30,90,85,255):Color.white;artworkTitle.text=label;
            action.text=main;other.text=alt;
            primary.gameObject.SetActive(!string.IsNullOrEmpty(main));
            extra.gameObject.SetActive(!string.IsNullOrEmpty(alt));
        }
    }
}
