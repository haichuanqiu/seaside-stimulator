using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    // Scene-configured UI graphic, sized by the map camera's world-space scale.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapRangeCircle : MaskableGraphic
    {
        [Min(.5f)] public float thickness=2;
        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();float outer=Mathf.Min(rectTransform.rect.width,rectTransform.rect.height)*.5f;if(outer<=0)return;
            float inner=Mathf.Max(0,outer-thickness);const int count=64;
            for(int i=0;i<=count;i++)
            {
                float a=i*Mathf.PI*2/count;var direction=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                vertices.AddVert(direction*outer,color,Vector2.zero);vertices.AddVert(direction*inner,color,Vector2.zero);
                if(i==count)continue;int n=i*2;vertices.AddTriangle(n,n+2,n+1);vertices.AddTriangle(n+1,n+2,n+3);
            }
        }
    }
}
