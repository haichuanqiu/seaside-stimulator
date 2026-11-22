using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class IslandChartGraphic : MonoBehaviour
    {
        [SerializeField] Image islandTemplate;
        [SerializeField] Color disabledTint=new Color32(110,135,145,255);
        Image[] islands;
        IslandChartView.Access[] access;
        public int selected=-1;
        public static Vector2 Center(ArrivalIslandDefinition definition)=>definition.mapPosition-new Vector2(610,-425);
        internal void Bind(ArrivalFlow flow,IslandChartView.Access[] states)
        {
            access=states;
            islands=new Image[states.Length];
            for(int i=0;i<states.Length;i++)
            {
                var definition=flow.islands[i].definition;
                var marker=Instantiate(islandTemplate,islandTemplate.transform.parent,false);
                marker.rectTransform.anchoredPosition=Center(definition);
                marker.rectTransform.sizeDelta=new Vector2(4.5f,3.4f)*definition.chartRadius;
                marker.gameObject.SetActive(true);
                islands[i]=marker;
            }
            Refresh();
        }
        internal void Refresh()
        {
            int available=System.Array.IndexOf(access,IslandChartView.Access.ForSale);
            bool unique=available>=0 && available==System.Array.LastIndexOf(access,IslandChartView.Access.ForSale);
            for(int i=0;i<islands.Length;i++)
            {
                islands[i].color=IslandChartView.CanTravel(access[i])?Color.white:disabledTint;
                islands[i].transform.GetChild(0).gameObject.SetActive(i==selected || selected<0 && unique && i==available);
            }
        }
    }
}
