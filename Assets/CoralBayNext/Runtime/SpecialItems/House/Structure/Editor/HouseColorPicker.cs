using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed class HouseColorPicker : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        static readonly Vector2 Wheel=new(66,62);
        const float Radius=54, ShadesX=150, ShadesY=61, ShadesWidth=172;
        const int Steps=7;
        float hue,saturation,value;
        int pointerId;
        bool dragging,shading;
        string binding;
        Color32 saved;
        Action<Color?> preview,commit;
        Color Current=>Color.HSVToRGB(hue,saturation,value);

        public void Present(string key,Color color,Action<Color?> onPreview,Action<Color?> onCommit)
        {
            Color32 next=color;
            next.a=255;
            if(binding!=key || !next.Equals(saved))
            {
                CancelDrag();
                binding=key;saved=next;
                ReadColor();
            }
            preview=onPreview;commit=onCommit;
        }

        void ReadColor()
        {
            Color.RGBToHSV(saved,out float h,out saturation,out value);
            if(saturation>.001f)hue=h;
            SetVerticesDirty();
        }
        void CancelDrag()
        {
            if(!dragging)return;
            dragging=false;
            preview?.Invoke(null);
            ReadColor();
        }
        protected override void OnDisable(){CancelDrag();base.OnDisable();}
        Vector2 Position(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var p);
            return p-rectTransform.rect.min;
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(dragging || e.button!=PointerEventData.InputButton.Left)return;
            var p=Position(e);
            shading=p.x>=ShadesX-9 && p.x<=ShadesX+ShadesWidth+9 && Mathf.Abs(p.y-ShadesY)<19;
            if(!shading && Vector2.Distance(p,Wheel)>Radius+4)return;
            dragging=true;pointerId=e.pointerId;Pick(p);
        }
        void Pick(Vector2 p)
        {
            if(shading)
            {
                value=Mathf.InverseLerp(ShadesX+3,ShadesX+ShadesWidth-3,p.x);
            }
            else
            {
                Vector2 d=(p-Wheel)/Radius;
                saturation=Mathf.InverseLerp(.06f,1f,d.magnitude);
                value=1f; // The wheel shows full brightness, with a white centre.
                if(saturation>.005f)hue=Mathf.Repeat(Mathf.Atan2(d.y,d.x)/(2*Mathf.PI),1f);
            }
            preview?.Invoke(Current);
            SetVerticesDirty();
        }
        public void OnDrag(PointerEventData e){if(dragging && pointerId==e.pointerId)Pick(Position(e));}
        public void OnPointerUp(PointerEventData e)
        {
            if(!dragging || pointerId!=e.pointerId)return;
            Pick(Position(e));dragging=false;
            var next=(Color32)Current;
            preview?.Invoke(null);
            if(next.Equals(saved))return;
            saved=next;commit?.Invoke(next);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Vector2 origin=rectTransform.rect.min;
            Color rim=new Color32(71,77,65,255),paper=new Color32(252,244,224,255);
            void Vertex(Vector2 p,Color col)=>mesh.AddVert(origin+p,col,Vector2.zero);
            void Disc(Vector2 center,float radius,Color middle,Func<float,Color> edge,int segments)
            {
                int start=mesh.currentVertCount;
                Vertex(center,middle);
                for(int j=0;j<=segments;j++)
                {
                    float t=j/(float)segments,angle=t*2*Mathf.PI;
                    Vertex(center+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,edge(t));
                    if(j>0)mesh.AddTriangle(start,start+j+1,start+j);
                }
            }
            void Dot(Vector2 center,float radius,Color c)=>Disc(center,radius,c,_=>c,32);
            Dot(Wheel,Radius+2,rim);
            Disc(Wheel,Radius,Color.white,h=>Color.HSVToRGB(h,1,1),96);
            float angle=hue*2*Mathf.PI;
            var marker=Wheel+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*(saturation==0f ? 0f : Mathf.Lerp(.06f,1f,saturation))*Radius;
            Dot(marker,6.2f,rim);Dot(marker,4.8f,paper);Dot(marker,2.8f,Current);
            for(int i=0;i<Steps;i++)
            {
                float t=i/(Steps-1f);
                var p=new Vector2(ShadesX+ShadesWidth*t,ShadesY);
                Dot(p,11,rim);Dot(p,10,Color.HSVToRGB(hue,saturation,t));
            }
            var pos=new Vector2(Mathf.Lerp(ShadesX+3,ShadesX+ShadesWidth-3,value),ShadesY-19);
            int tri=mesh.currentVertCount;
            Vertex(pos+new Vector2(-4,-2),rim);Vertex(pos+new Vector2(0,3),rim);Vertex(pos+new Vector2(4,-2),rim);
            mesh.AddTriangle(tri,tri+1,tri+2);
        }
    }
}
