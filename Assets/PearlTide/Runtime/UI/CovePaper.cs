using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    // A raised, softly rounded piece of stationery. No extra draw calls per rim.
    [AddComponentMenu("Pearl Tide/Cove Paper")]
    public sealed class CovePaper : Image
    {
        public float corner = 20;
        public bool pressedEdge = true;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var box=GetPixelAdjustedRect();
            if(box.width<1||box.height<1)return;
            const int steps=7, count=4*(steps+1);
            int last=-1;
            Color Tint(float v,float alpha=1f) => new Color(color.r*v,color.g*v,color.b*v,color.a*alpha);
            void Edge(float inset,float down, Color shade,bool light=false)
            {
                float x=box.width*.5f-inset,y=box.height*.5f-inset;
                float r=Mathf.Max(0,Mathf.Min(Mathf.Min(x,y),corner-inset));
                int index=vh.currentVertCount;
                for(int i=0;i<4;i++)
                {
                    var ctr=box.center+new Vector2((i==0||i==3?1:-1)*(x-r),(i<2?1:-1)*(y-r)-down);
                    for(int j=0;j<=steps;j++)
                    {
                        float a=(i+j/(float)steps)*Mathf.PI/2;
                        var pt=ctr+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                        var c=light ? Color.Lerp(shade,Color.white,.085f*(pt.y-box.yMin)/box.height):shade;
                        c.a=shade.a;
                        vh.AddVert(pt,c,Vector2.zero);
                    }
                }
                if(last>=0)for(int i=0;i<count;i++)
                {
                    int j=(i+1)%count;
                    vh.AddTriangle(last+i,index+i,last+j);
                    vh.AddTriangle(last+j,index+i,index+j);
                }
                last=index;
            }
            if(pressedEdge)
            {
                Edge(0,4,new Color(.04f,.14f,.15f,.23f*color.a));
                Edge(0,2,Tint(.72f));
                Edge(0,0,Tint(.83f));
                Edge(1,0,Tint(1.18f));
            }
            Edge(pressedEdge?2:0,0,color,true);
            int center=vh.currentVertCount;
            vh.AddVert(box.center,color,Vector2.zero);
            for(int i=0;i<count;i++)vh.AddTriangle(center,last+(i+1)%count,last+i);
        }
    }
}
