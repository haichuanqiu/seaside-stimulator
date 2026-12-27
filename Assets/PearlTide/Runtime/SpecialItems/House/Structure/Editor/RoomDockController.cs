using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class RoomDockController
    {
        readonly HouseEditorUI _owner;
        internal RoomDockController(HouseEditorUI _owner) => this._owner = _owner;

        internal void BindHouseDock()
        {
            var dock=(RectTransform)_owner.houseTools.transform;
            // The finishes page can open before BuildBuildingMode has ever run.
            _owner.selectStructure.gameObject.SetActive(false);
            _owner.gridSnap.gameObject.SetActive(false);
            var plus=(RectTransform)_owner.addStructure.transform;
            plus.SetParent(dock.parent,false);
            plus.anchorMin=plus.anchorMax=new Vector2(.5f,0);
            plus.pivot=Vector2.one*.5f;
            plus.sizeDelta=new Vector2(58,54);
            plus.anchoredPosition=new Vector2(0,45);
            _owner.addStructure.image.color=new Color32(255,206,107,255);
            var glyph=_owner.addStructure.GetComponentInChildren<Text>(true);
            glyph.resizeTextForBestFit=false;
            glyph.fontSize=36;
            glyph.alignment=TextAnchor.MiddleCenter;
            glyph.color=_owner.ink;
            _owner.addStructure.gameObject.SetActive(false);

            dock.anchorMin=Vector2.zero;
            dock.anchorMax=dock.pivot=Vector2.up;
            dock.offsetMin=Vector2.zero;
            dock.offsetMax=new Vector2(390,0);
            var paperImage=dock.GetComponent<Image>();
            if(paperImage)paperImage.color=_owner.paper;
            foreach(var page in new[]{_owner.structurePanel,_owner.replacementPanel,_owner.additionPanel})
            {
                page.transform.SetParent(dock,false);
                var background=page.GetComponent<Image>();
                if(background)background.color=_owner.paper;
            }
        }

        internal void FitHouseHeader(RectTransform dock)
        {
            // The strip and the editor use different CanvasScalers.
            var header=_owner.owner.HouseHeader;
            float inset=header ? header.rect.height*header.lossyScale.y/Mathf.Max(.001f,dock.lossyScale.y) : 0f;
            if(!Mathf.Approximately(dock.offsetMax.y,-inset))
                dock.offsetMax=new Vector2(390,-inset);
        }

        internal void LayoutHouseDock()
        {
            var dock=(RectTransform)_owner.houseTools.transform;
            FitHouseHeader(dock);
            _owner.lastDockSize=dock.rect.size;
            var page=(RectTransform)_owner.dockPage.transform;
            bool add=_owner.dockPage==_owner.additionPanel;
            bool replace=_owner.dockPage==_owner.replacementPanel && _owner.activeTab==HouseEditorUI.ActionTab.Replace;
            if(add || replace)
            {
                var content=add?_owner.additionContent:_owner.replacementContent;
                var scroll=content.GetComponentInParent<ScrollRect>(true);
                float top=add?68:120;
                float target=Mathf.Max(top+155,dock.rect.height-16);
                page.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,target);
                if(scroll)
                {
                    var area=(RectTransform)scroll.transform;
                    area.anchorMin=Vector2.zero;
                    area.anchorMax=Vector2.one;
                    area.offsetMin=new Vector2(16,12);
                    area.offsetMax=new Vector2(-16,-top);
                }
            }
            float height=page.rect.height;
            float scale=Mathf.Min(1,(dock.rect.height-16)/Mathf.Max(1,height));
            scale=Mathf.Min(scale,390f/Mathf.Max(1,page.rect.width));
            scale=Mathf.Clamp(scale,.65f,1);
            page.localScale=new Vector3(scale,scale,1);
            IslandBuildingEditor.TopLeft(page,(390-page.rect.width*scale)*.5f,8,page.rect.width,height);
        }
    }
}
