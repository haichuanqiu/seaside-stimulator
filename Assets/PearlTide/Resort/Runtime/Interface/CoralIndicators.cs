using UnityEngine;
using UnityEngine.UIElements;
using System.Collections.Generic;

namespace PearlResort
{
    // One authored overlay. Coordinates are in panel points, independent of display resolution.
    internal sealed class CoralIndicators
    {
        readonly VisualElement overlay, ring;
        readonly Label hint;
        readonly List<(Vector2 point,bool selected)> marks = new();
        float progress;
        bool harvesting;
        public CoralIndicators(VisualElement root)
        {
            overlay=root.Q("coralMarks");
            ring=root.Q("actionRing");
            hint=root.Q<Label>("coralHint");
            overlay.generateVisualContent+=DrawMarks;
            ring.generateVisualContent+=DrawRing;
        }

        public void Present(Camera camera,ShoreTerrain floor,Vector3 diver,ReefGarden garden,
            Plug selected,bool tongs,bool brushing,bool busy,float elapsed,string caption)
        {
            ring.style.display=busy?DisplayStyle.Flex:DisplayStyle.None;
            if(busy)
            {
                progress=elapsed;
                ring.MarkDirtyRepaint();
            }
            marks.Clear();
            harvesting=tongs;
            if(!busy&&(tongs||brushing))
            foreach(var site in garden.sites)
            {
                if(site.stage==ReefStage.Loose)continue;
                if(tongs?!site.Mature:!site.Dirty(garden.dawn))continue;
                foreach(var plug in site.plugs)
                {
                    if(!plug.surface||(tongs?site.Rack&&plug.days<2:!plug.Dirty(garden.dawn)))continue;
                    if(tongs&&!site.Rack&&plug.cell!=0)continue;
                    if(brushing&&!plug.patch)continue;
                    Bounds b=brushing?plug.patch.Target:plug.Bounds;
                    if(b.SqrDistance(diver)>64)continue;
                    var line=b.center-camera.transform.position;
                    var ray=new Ray(camera.transform.position,line);
                    if(floor.Raycast(ray,out _,line.magnitude))continue;
                    if(brushing&&garden.Obscured(ray,line.magnitude-b.extents.y-.06f))continue;
                    var v=camera.WorldToViewportPoint(b.center+camera.transform.up*b.extents.y);
                    if(v.z<=0||v.x<.01f||v.x>.99f||v.y<.02f||v.y>.95f)continue;
                    var point=new Vector2(v.x*overlay.parent.contentRect.width,(1-v.y)*overlay.parent.contentRect.height-12);
                    marks.Add((point,plug==selected));
                }
            }
            overlay.style.display=marks.Count>0?DisplayStyle.Flex:DisplayStyle.None;
            if(marks.Count>0)overlay.MarkDirtyRepaint();
            hint.style.display=marks.Count>0 && !string.IsNullOrEmpty(caption)?DisplayStyle.Flex:DisplayStyle.None;
            if(hint.text!=caption)hint.text=caption;
        }

        void DrawMarks(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            pen.lineCap=LineCap.Round;
            foreach(var mark in marks)
            {
                var pt=mark.point;
                var size=mark.selected?12f:9f;
                pen.BeginPath();
                pen.MoveTo(pt+Vector2.down*size);
                pen.LineTo(pt+Vector2.right*size);
                pen.LineTo(pt+Vector2.up*size);
                pen.LineTo(pt+Vector2.left*size);
                pen.ClosePath();
                pen.fillColor=mark.selected?new Color32(255,200,89,255):new Color32(19,69,64,240);
                pen.Fill();
                pen.lineWidth=1.7f;
                pen.strokeColor=new Color32(255,247,207,255);
                pen.Stroke();
                pen.BeginPath();
                pen.MoveTo(pt+new Vector2(-3,0));
                if(harvesting)pen.LineTo(pt+new Vector2(-1,2));
                pen.LineTo(pt+new Vector2(3,harvesting?-2:0));
                pen.lineWidth=2;
                pen.strokeColor=mark.selected?new Color32(29,63,53,255):new Color32(255,226,140,255);
                pen.Stroke();
            }
        }

        void DrawRing(MeshGenerationContext ctx)
        {
            var pen=ctx.painter2D;
            var center=ring.contentRect.center;
            pen.lineCap=LineCap.Round;
            pen.BeginPath();pen.Arc(center,20,0,360);
            pen.strokeColor=new Color32(12,39,41,205);pen.lineWidth=7;pen.Stroke();
            if(progress<=0)return;
            pen.BeginPath();pen.Arc(center,20,-90,-90+progress*360);
            pen.strokeColor=new Color32(255,221,135,255);pen.lineWidth=4;pen.Stroke();
        }
    }
}
