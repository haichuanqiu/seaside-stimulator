using System;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    // One reusable picker for the item and house inspectors.
    internal sealed class OutlinePresetPalette
    {
        internal const int Width=320, Height=134;
        readonly RectTransform panel;
        readonly Button[] buttons=new Button[CurveTemplates.ClosedCount];
        readonly HouseOutlinePresetIcon[] icons=new HouseOutlinePresetIcon[CurveTemplates.ClosedCount];
        object active;
        int state;
        public OutlinePresetPalette(Transform parent,Button template,int x,int y,Action<int> select)
        {
            panel=new GameObject("轮廓预设",typeof(RectTransform)).GetComponent<RectTransform>();
            panel.SetParent(parent,false);
            IslandBuildingEditor.TopLeft(panel,x,y,Width,Height);
            for(int i=0;i<buttons.Length;i++)
            {
                int index=i;
                var shape=HouseOutlinePreset.Shapes[i];
                var button=buttons[i]=IslandBuildingEditor.PaperButton(template,panel,shape.Name,()=>select(index));
                IslandBuildingEditor.TopLeft(button,i%4*81,i/4*69,76,64);
                var label=button.GetComponentInChildren<Text>(true);
                IslandBuildingEditor.TopLeft(label,1,36,74,24);
                label.alignment=TextAnchor.MiddleCenter;
                label.resizeTextForBestFit=false;
                label.fontSize=16;
                var icon=icons[i]=new GameObject("轮廓",typeof(RectTransform),typeof(CanvasRenderer),typeof(HouseOutlinePresetIcon))
                    .GetComponent<HouseOutlinePresetIcon>();
                icon.transform.SetParent(button.transform,false);
                IslandBuildingEditor.TopLeft(icon,25,7,26,26);
                icon.Shape=shape;icon.raycastTarget=false;
            }
            Hide();
        }
        public void Hide()
        {
            active=null;
            if(panel.gameObject.activeSelf)panel.gameObject.SetActive(false);
        }
        public void Show(object tool,int revision,Vector2[] room=null)
        {
            if(tool==null){Hide();return;}
            if(active==tool && state==revision)return;
            active=tool;state=revision;
            panel.gameObject.SetActive(true);
            var curve=(tool as OutlineEditTool)?.CurrentShape;
            for(int i=0;i<buttons.Length;i++)
            {
                var shape=icons[i].Shape;
                bool selected=room!=null ? shape.Matches(room,shape.Fit(room)) :
                    curve!=null && Matches(curve,CurveTemplates.Create(curve,i,((OutlineEditTool)tool).FrameSize));
                var ink=new Color32(24,79,75,255);
                buttons[i].image.color=selected ? ink:new Color32(237,228,203,255);
                icons[i].color=selected ? new Color32(255,242,204,255):ink;
                buttons[i].GetComponentInChildren<Text>(true).color=icons[i].color;
            }
        }

        // Identical outlines can have different starting knots or side numbering.
        static bool Matches(PlatformOutline current,PlatformOutline target)
        {
            if(current.KnotCount!=target.KnotCount)return false;
            var a=current.WindowPoints();var b=target.WindowPoints();
            if(a.Count!=b.Count)return false;
            int start=a.FindIndex(p=>(p-b[0]).sqrMagnitude<1e-9f);
            if(start<0)return false;
            for(int i=1;i<a.Count;i++)
                if((a[(start+i)%a.Count]-b[i]).sqrMagnitude>=1e-9f)return false;
            return true;
        }
    }
}
