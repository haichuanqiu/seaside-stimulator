using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class HouseCommandIcon : MaskableGraphic
    {
        public enum Shape { Back, Turn, Remove, Undo, Redo, Close }
        public Shape shape;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float scale=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)/32f;
            Vector2 Point(float x,float y) => rectTransform.rect.center+
                new Vector2(shape==Shape.Redo?-x:x,y)*scale;
            void Line(float x,float y,float u,float v)
            {
                var a=Point(x,y);var b=Point(u,v);
                var d=(b-a).normalized*1.45f*scale;
                var n=new Vector2(-d.y,d.x);
                int i=mesh.currentVertCount;
                mesh.AddVert(a-d+n,color,Vector2.zero);mesh.AddVert(b+d+n,color,Vector2.zero);
                mesh.AddVert(b+d-n,color,Vector2.zero);mesh.AddVert(a-d-n,color,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            void Arc(float x,float y,float radius,float from,float to)
            {
                float a=from*Mathf.Deg2Rad;
                for(int i=1;i<=28;i++)
                {
                    float b=Mathf.Lerp(from,to,i/28f)*Mathf.Deg2Rad;
                    Line(x+radius*Mathf.Cos(a),y+radius*Mathf.Sin(a),x+radius*Mathf.Cos(b),y+radius*Mathf.Sin(b));
                    a=b;
                }
            }
            switch(shape)
            {
                case Shape.Close:
                    Line(-9,-9,9,9);Line(-9,9,9,-9);break;
                case Shape.Back:
                    Line(-11,0,12,0);Line(-11,0,-2,9);Line(-11,0,-2,-9);break;
                case Shape.Turn:
                    Arc(0,0,11,142,-153);Line(-2,-11,-10,-6);Line(-10,-6,-9,-14);break;
                case Shape.Remove:
                    Line(-11,8,11,8);Line(-3,12,3,12);
                    Line(-9,7,-7,-12);Line(-7,-12,7,-12);Line(7,-12,9,7);
                    Line(-3,3,-2,-7);Line(3,3,2,-7);break;
                default:
                    Arc(3,-2,8,90,-78);Line(3,6,-11,6);
                    Line(-11,6,-5,12);Line(-11,6,-5,0);break;
            }
        }
    }
}
