using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    public enum TouchAction { Jump, Interact, Use, Bag, Dive, Rotate, Return }

    public sealed class TouchOverlay
    {
        public static TouchOverlay Current => IslandTouchInput.Hud;
        readonly TouchPad[] buttons=new TouchPad[(int)TouchAction.Return+1];
        readonly Text[] captions=new Text[(int)TouchAction.Return+1];
        readonly TouchPad stick;
        readonly RectTransform root, bar, fill;
        readonly Canvas layer;
        static readonly Color Ink=new(.04f,.22f,.23f,.78f);
        static readonly Color Cream=new(1,.96f,.85f,.94f);
        int requested, visible;
        bool walking, building, showProgress;

        public bool Pressed(TouchAction action) => buttons[(int)action].pressed;
        public bool Held(TouchAction action) => buttons[(int)action].Held;
        public Vector3 Movement => new(stick.axis.x,0,stick.axis.y);
        public bool Sprint => stick.axis.sqrMagnitude>.9f;
        public float Zoom => IslandPointer.touch.pinch;
        public Vector2 Orbit => IslandPointer.touch.orbit;
        public Vector2 Pan => IslandPointer.touch.pan;

        static CovePaper Paper(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size, Color color, bool interactive=false)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(CovePaper));
            var p=go.GetComponent<CovePaper>();
            var r=p.rectTransform;
            r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=anchor;
            r.sizeDelta=size;
            r.anchoredPosition=offset;
            p.corner=size.y*.5f;
            p.pressedEdge=false;
            p.color=color;
            p.raycastTarget=interactive;
            return p;
        }

        internal TouchOverlay(Transform parent)
        {
            var canvas=new GameObject("移动操作",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root=(RectTransform)canvas.transform;
            root.SetParent(parent,false);
            layer=canvas.GetComponent<Canvas>();
            layer.renderMode=RenderMode.ScreenSpaceOverlay;
            layer.sortingOrder=32000;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;

            var pad=Paper("移动",root,Vector2.zero,new(128,128),new(166,166),new Color(.04f,.22f,.23f,.38f),true);
            stick=pad.gameObject.AddComponent<TouchPad>();
            stick.knob=Paper("摇杆",pad.transform,Vector2.one*.5f,Vector2.zero,new(66,66),Cream).rectTransform;
            void Key(TouchAction id,string name,float x,float y)
            {
                var p=Paper(name,root,Vector2.right,new(-x,y),new(99,80),Cream,true);
                buttons[(int)id]=p.gameObject.AddComponent<TouchPad>();
                var label=new GameObject("文字",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                label.rectTransform.SetParent(p.transform,false);
                label.rectTransform.sizeDelta=p.rectTransform.sizeDelta;
                label.font=IslandUIFont.Display;
                label.fontSize=23;
                label.alignment=TextAnchor.MiddleCenter;
                label.color=new Color(.04f,.23f,.24f);
                label.raycastTarget=false;
                label.text=name;
                captions[(int)id]=label;
            }
            Key(TouchAction.Jump,"跳跃",91,88);
            Key(TouchAction.Interact,"互动",202,88);
            Key(TouchAction.Use,"使用",91,180);
            Key(TouchAction.Bag,"背包",202,180);
            Key(TouchAction.Dive,"潜水",91,88);
            Key(TouchAction.Return,"返回",91,272);
            Key(TouchAction.Rotate,"旋转",202,88);
            bar=Paper("直线节点",root,Vector2.zero,Vector2.zero,new(128,14),Ink).rectTransform;
            fill=Paper("长按进度",bar,new(0,.5f),new(4,0),new(120,8),new Color(1,.81f,.36f)).rectTransform;
            fill.pivot=new Vector2(0,.5f);
            fill.anchoredPosition=new Vector2(4,0);
            Hide();
        }

        public void ShowStick() => walking=true;
        public void BuildStick() => building=walking=true;

        // Both walking modes use the same thumb position for vertical movement.
        public void Walk(bool swimming, bool submerged)
        {
            walking=true;
            if (swimming && !submerged) Show(TouchAction.Dive);
            else Show(TouchAction.Jump,submerged?"上浮":"跳跃");
        }

        public void Show(TouchAction action,string caption=null)
        {
            int i=(int)action;
            requested|=1<<i;
            if (caption!=null && captions[i].text!=caption) captions[i].text=caption;
        }

        internal void BeginFrame()
        {
            building=walking=showProgress=false;
            requested=0;
            foreach (var button in buttons) button.Sample();
        }
        internal void Progress(Vector2 pixel,float fraction)
        {
            showProgress=true;
            Vector2 p=pixel/layer.scaleFactor;
            p.y+=p.y>root.rect.height-96 ? -76 : 76;
            p.x=Mathf.Clamp(p.x,70,root.rect.width-70);
            bar.anchoredPosition=p;
            fill.sizeDelta=new Vector2(120*fraction,8);
        }
        internal void Present()
        {
            var pad=(RectTransform)stick.transform;
            if(!stick.Held) pad.anchoredPosition=new Vector2(128,building?234:128);
            if (stick.gameObject.activeSelf!=walking) stick.gameObject.SetActive(walking);
            if (bar.gameObject.activeSelf!=showProgress) bar.gameObject.SetActive(showProgress);
            if (requested==visible) return;
            visible=requested;
            for (int i=0;i<buttons.Length;i++) buttons[i].gameObject.SetActive((visible&(1<<i))!=0);
        }
        internal void Hide()
        {
            BeginFrame();
            visible=-1;
            Present();
        }
    }
}
