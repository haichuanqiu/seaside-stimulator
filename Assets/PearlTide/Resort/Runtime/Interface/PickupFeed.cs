using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    public partial class IslandPlay
    {
        sealed class Pickup
        {
            public VisualElement row, icon;
            public Label caption, amount;
            public float received;
            public int count;
            public Gain kind;
            public Item coral;
        }
        Pickup[] feed;
        const float Hold=2.15f, Fade=.65f;

        void BindFeed()
        {
            var stack=ui.Q("pickups");
            feed=new Pickup[stack.childCount+1];
            for(int i=0;i<feed.Length;i++)
            {
                var row=i==0?ui.Q("echoGain"):stack[i-1];
                feed[i]=new Pickup{row=row,icon=row[0],caption=(Label)row[1],amount=(Label)row[2]};
                row.style.display=DisplayStyle.None;
            }
        }

        void ShowGain(Gain kind,int count,Item coral)
        {
            if(count<=0)return;
            float now=Time.unscaledTime;
            Pickup slot=null;
            foreach(var item in feed)
            {
                if((kind==Gain.Echo)!=(item==feed[0]))continue;
                if(item.count>0 && item.kind==kind && item.coral==coral && now-item.received<Hold+Fade)
                {
                    item.count+=count;
                    item.amount.text="+"+item.count.ToString("N0");
                    item.received=now;
                    item.row.style.opacity=1;
                    return;
                }
                if(slot==null || item.count==0 || (slot.count!=0&&item.received<slot.received))slot=item;
            }
            slot.kind=kind;
            slot.coral=coral;
            slot.count=count;
            slot.received=now;
            slot.row.BringToFront();
            slot.row.style.display=DisplayStyle.Flex;
            slot.row.style.opacity=1;
            slot.caption.text=kind==Gain.Coral?ItemName(coral):words.gains[(int)kind];
            slot.amount.text="+"+count.ToString("N0");
            var art=slot.icon;
            art.generateVisualContent-=DrawFish;
            art.generateVisualContent-=DrawShell;
            art.generateVisualContent-=DrawEcho;
            art.generateVisualContent-=DrawConch;
            art.generateVisualContent-=DrawUniversal;
            art.style.backgroundImage=StyleKeyword.None;
            art.style.unityBackgroundImageTintColor=Color.white;
            switch(kind)
            {
                case Gain.Coral:SetStackImage(art,coral);break;
                case Gain.Shell:art.generateVisualContent+=DrawShell;break;
                case Gain.Fish:art.generateVisualContent+=DrawFish;break;
                case Gain.Seed:art.style.backgroundImage=designs[6].icon;break;
                case Gain.Coconut:art.style.backgroundImage=designs[8].icon;break;
                case Gain.Money:art.style.backgroundImage=icons[3];art.style.unityBackgroundImageTintColor=new Color(.76f,.46f,.09f);break;
                case Gain.Echo:art.generateVisualContent+=DrawEcho;break;
                case Gain.Conch:art.generateVisualContent+=DrawConch;break;
                case Gain.Universal:art.generateVisualContent+=DrawUniversal;break;
            }
            art.MarkDirtyRepaint();
        }

        internal void TickFeed()
        {
            foreach(var item in feed)
            {
                if(item.count==0)continue;
                float age=Time.unscaledTime-item.received;
                if(age<Hold)continue;
                item.row.style.opacity=1-Mathf.SmoothStep(0,1,(age-Hold)/Fade);
                if(age<Hold+Fade)continue;
                item.row.style.display=DisplayStyle.None;
                item.count=0;
            }
        }
        static void DrawEcho(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            pen.lineCap=LineCap.Round;
            for(int i=0;i<3;i++)
            {
                pen.strokeColor=Color.Lerp(new Color32(29,99,139,255),new Color32(38,183,173,255),i*.5f);
                pen.lineWidth=3;
                float y=10+i*6;
                pen.BeginPath();pen.MoveTo(new Vector2(7,y));
                pen.BezierCurveTo(new Vector2(14,y-8),new Vector2(21,y+8),new Vector2(29,y));
                pen.Stroke();
            }
        }
        static void DrawConch(MeshGenerationContext ctx)=>Spiral(ctx,new Color32(25,143,140,255));
        static void DrawUniversal(MeshGenerationContext ctx)=>Spiral(ctx,new Color32(193,109,27,255));
        static void Spiral(MeshGenerationContext ctx,Color ink)
        {
            var pen=ctx.painter2D;
            pen.lineCap=LineCap.Round;
            pen.strokeColor=ink;pen.lineWidth=3;
            pen.BeginPath();pen.MoveTo(new Vector2(18,16));
            for(int i=1;i<=60;i++)
            {
                float a=i*.21f;
                pen.LineTo(new Vector2(18,16)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(i*.2f));
            }
            pen.Stroke();
        }
        static void DrawShell(MeshGenerationContext context)
        {
            var p=context.painter2D;
            p.lineWidth=1.3f;
            p.strokeColor=new Color(.67f,.3f,.17f);
            for(int i=-2;i<=2;i++)
            {
                var a=new Vector2(18+i*6,6+i*i*1.7f);
                p.fillColor=i%2==0?new Color(1,.67f,.45f):new Color(1,.84f,.64f);
                p.BeginPath();
                p.MoveTo(new Vector2(18+i*1.5f,26));
                p.LineTo(a+new Vector2(-3,0));
                p.BezierCurveTo(a+new Vector2(-3,-5),a+new Vector2(3,-5),a+new Vector2(3,0));
                p.ClosePath();p.Fill();p.Stroke();
            }
        }
    }
}
