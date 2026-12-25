using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    // Printed water and ferry routes under the four map illustrations.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SeaChartWash : MaskableGraphic
    {
        public FerryPrint harbours;
        Vector2[] last=new Vector2[4];
        Vector2 Center(int i)
        {
            var r=rectTransform.rect;
            return r.min+Vector2.Scale(harbours.mounts[i].anchorMin,r.size);
        }
        void LateUpdate()
        {
            if(!harbours)return;
            for(int i=0;i<4;i++)
            {
                var now=Center(i);
                if((last[i]-now).sqrMagnitude>.01f){last[i]=now;SetVerticesDirty();}
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r=rectTransform.rect;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color lower,Color upper)
            {
                int start=vh.currentVertCount;
                vh.AddVert(a,lower,Vector2.zero);vh.AddVert(b,upper,Vector2.zero);
                vh.AddVert(c,upper,Vector2.zero);vh.AddVert(d,lower,Vector2.zero);
                vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
            }
            void Ink(Vector2 a, Vector2 b,float thickness,Color color)
            {
                var side=Vector2.Perpendicular(b-a).normalized*thickness*.5f;
                Quad(a-side,a+side,b+side,b-side,color,color);
            }
            Quad(r.min,new Vector2(r.xMin,r.yMax),r.max,new Vector2(r.xMax,r.yMin),
                new Color32(11,87,108,239),new Color32(65,166,175,230));
            var rng=new System.Random(146);
            for(int i=0;i<96;i++)
            {
                float x=r.xMin+(float)rng.NextDouble()*r.width,y=r.yMin+(float)rng.NextDouble()*r.height;
                var color=new Color32(171,238,219,(byte)rng.Next(24,66));
                float size=rng.Next(10,21);
                for(int j=0;j<9;j++)
                {
                    float y0=y-Mathf.Sin(j*Mathf.PI/3)*size*.12f;
                    float y1=y-Mathf.Sin((j+1)*Mathf.PI/3)*size*.12f;
                    Ink(new Vector2(x+j*size/3,y0),new Vector2(x+(j+1)*size/3,y1),1.8f,color);
                }
            }
            if(!harbours||harbours.mounts==null||harbours.mounts.Length<4)return;
            void Passage(int a,int b,int bend)
            {
                if(!harbours.mounts[a].gameObject.activeSelf||!harbours.mounts[b].gameObject.activeSelf)return;
                Vector2 start=Center(a),end=Center(b);
                int count=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(start,end)/14),2,180);
                Vector2 Point(float k)=>Vector2.Lerp(start,end,k)+Vector2.up*Mathf.Sin(k*Mathf.PI)*bend;
                for(int j=0;j<count;j++)Ink(Point(j/(float)count),Point((j+.53f)/count),2.5f,new Color32(255,240,181,164));
            }
            Passage(1,2,12);Passage(2,0,15);Passage(0,3,-36);
        }
    }
}
