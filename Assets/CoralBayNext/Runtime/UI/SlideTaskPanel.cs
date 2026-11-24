using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class SlideTaskPanel:MonoBehaviour
    {
        public Text distanceLabel,seaLabel,statusLabel;
        public void Show(float distance,float required,bool inSea,string status,bool showTarget)
        {
            if(distanceLabel)distanceLabel.text=showTarget ? (distance>=required?"✓ ":"○ ")+"滑行距离 "+distance.ToString("0.0")+" / "+required.ToString("0.0")+" 米" : "滑行距离 "+distance.ToString("0.0")+" 米";
            if(seaLabel)seaLabel.text=(inSea?"✓ ":"○ ")+"进入海中";
            if(statusLabel)statusLabel.text=status;
        }
    }
}
