using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed class FerryPrint : MonoBehaviour
    {
        public RawImage[] islands;
        public Text[] tags;
        public Image[] tickets;
        public RawImage postcard;
        public Text promise;
        public RectTransform[] mounts;
        static int Tile(string key)=>key switch{"postmark"=>0,"blue-bay"=>1,"crescent"=>2,_=>3};
        static void Paint(RawImage art,int i)
        {
            art.uvRect=new Rect(i%2*.5f+.008f,i<2?.513f:.008f,.484f,.477f);
        }
        public void Place(int i,Vector3 xyz,string key,float zoom,bool picked)
        {
            var marker=mounts[i];
            bool visible=xyz.z>0&&xyz.x>=-.1f&&xyz.y>=-.1f&&xyz.x<=1.1f&&xyz.y<=1.1f;
            marker.gameObject.SetActive(visible);
            if(!visible)return;
            marker.anchorMin=marker.anchorMax=new Vector2(xyz.x,xyz.y);
            float size=Mathf.Clamp(550f/zoom,106,217)*(picked?1.09f:1);
            islands[i].rectTransform.sizeDelta=new Vector2(size,size*.91f);
            tickets[i].rectTransform.anchoredPosition=Vector2.down*size*.41f;
            Paint(islands[i],Tile(key));
        }
        public void Refresh(int i,ArrivalFlow.Island island,bool picked)
        {
            var gold=new Color32(255,199,93,255);
            var pale=new Color32(255,249,219,255);
            var leaf=new Color32(19,83,81,255);
            tags[i].text=island.name+(island.owned?"  ·  已登岛":"  ·  "+island.price.ToString("N0"));
            tickets[i].color=picked?gold:island.owned?leaf:pale;
            tags[i].color=!picked&&island.owned?pale:leaf;
            if(!picked)return;
            int tile=Tile(island.definition.islandId);
            Paint(postcard,tile);
            promise.text=new[]{"一间水屋与绯枝珊瑚","转角水屋  ·  碧冠珊瑚","细长沙洲  ·  金阶珊瑚","培育夜卷，带走荧光海"}[tile];
        }
    }
}
