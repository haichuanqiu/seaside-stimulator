using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    // Draw the marks at the final UI scale so they stay crisp at any resolution.
    internal static class IslandInk
    {
        public static void Bind(VisualElement root)
        {
            root.Query<Label>(className:"seal").ForEach(seal=>seal.generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                var center=seal.localBound.size*.5f;
                var radius=center.x-5;
                pen.strokeColor=seal.resolvedStyle.color;
                pen.lineWidth=1.3f;
                pen.BeginPath();
                pen.Arc(center,radius,0,360);
                pen.Stroke();
                pen.lineWidth=2.5f;
                pen.lineCap=LineCap.Round;
                for(int i=0;i<32;i++)
                {
                    pen.BeginPath();
                    pen.Arc(center,radius+4,i*11.25f,i*11.25f+4);
                    pen.Stroke();
                }
            });

            root.Query(className:"tickBox").ForEach(box=>box.generateVisualContent+=ctx=>{
                if(!box.parent.ClassListContains("built"))return;
                var pen=ctx.painter2D;
                pen.strokeColor=new Color32(255,251,220,255);
                pen.lineWidth=3;
                pen.lineCap=LineCap.Round;
                pen.BeginPath();
                pen.MoveTo(new Vector2(4,10));
                pen.LineTo(new Vector2(9,15));
                pen.LineTo(new Vector2(18,5));
                pen.Stroke();
            });

            root.Query<Label>(className:"inkTitle").ForEach(title=>title.generateVisualContent+=ctx=>{
                var pen=ctx.painter2D;
                pen.strokeColor=new Color32(233,151,79,240);
                pen.lineCap=LineCap.Round;
                pen.lineWidth=3;
                float y=title.layout.height-4;
                float width=title.layout.width;
                pen.BeginPath();
                pen.MoveTo(new Vector2(2,y));
                pen.BezierCurveTo(new Vector2(width*.4f,y-6),new Vector2(width*.8f,y-4),new Vector2(width,y-2));
                pen.Stroke();
            });
        }
    }
}
