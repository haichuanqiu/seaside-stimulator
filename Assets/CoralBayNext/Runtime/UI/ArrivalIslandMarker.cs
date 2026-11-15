using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class ArrivalIslandMarker : MonoBehaviour
    {
        public Image icon;
        public Text label, badge;
        public Button button;
        public GameObject selection;
        public ArrivalIslandDefinition Definition { get; private set; }
        public void Bind(ArrivalIslandDefinition definition, ArrivalFlow flow, int index)
        {
            Definition=definition;label.text=definition.displayName;
            icon.sprite=definition.mapIcon;icon.color=definition.mapIcon?Color.white:new Color(.24f,.55f,.37f);
            selection.SetActive(false);button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>flow.SelectIsland(index));
        }
    }
}
