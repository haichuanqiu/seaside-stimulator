using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public sealed partial class HouseEditorUI
    {
        bool platformDetails;
        GameObject dockPage;

        Vector2 lastDockSize;

        internal void TogglePlatformDetails()
        {
            if(!PlatformSelected || outlineHost!=null)return;
            platformDetails=!platformDetails;
            treeOpen=false;
            RefreshBuildingMode();
        }

        void BindHouseDock()
        {
            var dock=(RectTransform)houseTools.transform;
            // The finishes page can open before BuildBuildingMode has ever run.
            selectStructure.gameObject.SetActive(false);
            gridSnap.gameObject.SetActive(false);
            var plus=(RectTransform)addStructure.transform;
            plus.SetParent(dock.parent,false);
            plus.anchorMin=plus.anchorMax=new Vector2(.5f,0);
            plus.pivot=Vector2.one*.5f;
            plus.sizeDelta=new Vector2(58,54);
            plus.anchoredPosition=new Vector2(0,45);
            addStructure.image.color=new Color32(255,206,107,255);
            var glyph=addStructure.GetComponentInChildren<Text>(true);
            glyph.resizeTextForBestFit=false;
            glyph.fontSize=36;
            glyph.alignment=TextAnchor.MiddleCenter;
            glyph.color=ink;
            addStructure.gameObject.SetActive(false);

            dock.anchorMin=Vector2.zero;
            dock.anchorMax=dock.pivot=Vector2.up;
            dock.offsetMin=Vector2.zero;
            dock.offsetMax=new Vector2(390,0);
            var paperImage=dock.GetComponent<Image>();
            if(paperImage)paperImage.color=paper;
            foreach(var page in new[]{structurePanel,replacementPanel,additionPanel})
            {
                page.transform.SetParent(dock,false);
                var background=page.GetComponent<Image>();
                if(background)background.color=paper;
            }
        }

        void FitHouseHeader(RectTransform dock)
        {
            // The strip and the editor use different CanvasScalers.
            var header=owner.HouseHeader;
            float inset=header ? header.rect.height*header.lossyScale.y/Mathf.Max(.001f,dock.lossyScale.y) : 0f;
            if(!Mathf.Approximately(dock.offsetMax.y,-inset))
                dock.offsetMax=new Vector2(390,-inset);
        }

        void LayoutHouseDock()
        {
            var dock=(RectTransform)houseTools.transform;
            FitHouseHeader(dock);
            lastDockSize=dock.rect.size;
            var page=(RectTransform)dockPage.transform;
            float height=page.rect.height;
            float scale=Mathf.Min(1,(dock.rect.height-16)/Mathf.Max(1,height));
            scale=Mathf.Min(scale,390f/Mathf.Max(1,page.rect.width));
            scale=Mathf.Clamp(scale,.65f,1);
            page.localScale=new Vector3(scale,scale,1);
            IslandBuildingEditor.TopLeft(page,(390-page.rect.width*scale)*.5f,8,page.rect.width,height);
        }
    }
}
