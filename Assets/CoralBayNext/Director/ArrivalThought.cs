using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Director
{
    public sealed class ArrivalThought : MonoBehaviour
    {
        [SerializeField] TMPro.TextMeshProUGUI words;
        [SerializeField] RectTransform arrow;
        BuildingSession lastSession;
        int revision = -1;
        bool connected;

        public void PromptBookClose(InspirationBookView book) =>
            Show("嗯，我想好了。先合上手记，去岸边搭一间水屋吧。", book.CloseButton);

        public void PresentWindow(IslandGameSession game, bool reading)
        {
            var build = game.BuildingEditor;
            var doc = build.Session?.Document;
            if (doc == null) { gameObject.SetActive(false); return; }
            if (HasWindow(build.SavedLayout))
            {
                PromptPhoto(game, reading, "沿栈道走进装好窗的房间。打开「一扇海景窗」，从屋里透过窗户拍到海面。");
                return;
            }
            if (reading) { Show("想在屋里看看海。先合上手记，去给水屋装一扇窗吧。",game.NotebookView.CloseButton); return; }
            if (build.IsEditing && HasWindow(doc))
            {
                Show("窗装好了。完成编辑，保存下来，再走进屋里看看海。",build.close);
                return;
            }
            if (!build.IsEditing) { Show("打开建造工具，给水屋装窗。",game.Interface.BuildButton); return; }
            var nav = build.GetComponent<HouseBuildingHandler>().houseNavigation;
            if (nav.HouseId == null)
            {
                var house = doc.nodes.OfType<HouseNode>().FirstOrDefault(h=>build.TryGetNodeObject(h.id,out var root)&&root.activeInHierarchy);
                Vector2? position = null;
                if (house != null && build.TryGetNodeObject(house.id,out var target))
                {
                    var screen = build.sceneCamera.WorldToScreenPoint(target.transform.position+Vector3.up*2f);
                    if (screen.z>0 && screen.x>0 && screen.x<Screen.width && screen.y>0 && screen.y<Screen.height) position=screen;
                }
                Show("先在场景里点一下水屋。",null,worldPoint:position);
            }
            else if (!(doc.Find(nav.ActiveFloorId) is HouseFloorNode floor) || floor.index != 0)
                Show("点楼层按钮，切换到一层。",nav.nextFloor);
            else if (build.IsPlacing && build.HeldItemDefinition?.id=="villa-window")
                Show("把窗移到一层的墙上，出现放置预览后点击。",null,true);
            else
                Show("在「门窗与楼梯」里选一扇窗。",Card(build,"villa-window") ?? build.DoorsTool);
        }

        internal static bool HasWindow(BuildingDocument doc) => doc != null && doc.nodes.OfType<ItemNode>().Any(item =>
            item.itemId == "villa-window" && doc.Find(item.parentId) is HouseFloorNode);

        internal static bool HasUmbrella(BuildingDocument layout) => layout != null && layout.nodes.OfType<ItemNode>().Any(
            item => item.itemId == "sun-umbrella" && string.IsNullOrEmpty(item.parentId));

        public void PresentSunset(IslandGameSession game, bool reading)
        {
            var build = game.BuildingEditor;
            if (HasUmbrella(build.SavedLayout))
            {
                if (!reading && game.CapturePanel.AssignedTaskId == "parasol-sunset")
                {
                    gameObject.SetActive(false);
                    return;
                }
                PromptPhoto(game, reading, reading
                    ? "点一下拍照按钮，开始取景吧。"
                    : "打开灵感手记，选「伞下的落日」。");
                return;
            }
            if (reading) { Show("想在伞下看日落。先合上手记，到沙滩上撑一把伞吧。",game.NotebookView.CloseButton); return; }
            if (!build.IsEditing) { Show("打开建造工具，找一把沙滩遮阳伞。",game.Interface.BuildButton); return; }
            if (HasUmbrella(build.Session?.Document))
                Show("确认伞立在露出水面的沙滩上，然后完成编辑并保存。",build.close);
            else if (!build.IsPlacing && build.GetComponent<HouseBuildingHandler>().houseNavigation.HouseId != null)
                Show("按 Esc 清除房屋选择，切回岛上的户外家具。",null);
            else if (build.IsPlacing && build.HeldItemDefinition?.id=="sun-umbrella")
                Show("选一片露出水面的沙滩，把遮阳伞放在那里。",null,true);
            else
                Show("在「户外家具」里选一把遮阳伞。",Card(build,"sun-umbrella") ?? build.FurnitureTool);
        }

        BuildingDocument observedLayout;
        int observedRevision;
        string observedPage;
        SlideNode firstSlide;
        bool beachToy, waterToy;
        int branches, houses, paths;
        void ObserveBuild(IslandBuildingEditor build,string page)
        {
            var doc=build.IsEditing ? build.Session?.Document : build.SavedLayout;
            int version=build.IsEditing ? build.Session.Revision : -1;
            if(doc==observedLayout && version==observedRevision && page==observedPage)return;
            observedLayout=doc;observedRevision=version;observedPage=page;
            firstSlide=null;beachToy=waterToy=false;branches=houses=paths=0;
            if(doc==null)return;
            if(page=="long-slide")firstSlide=doc.nodes.OfType<SlideNode>().FirstOrDefault();
            else if(page=="shore-and-water")
            {
                (beachToy, waterToy) = PostcardConditions.WaterPropPair(build);
            }
            else
            {
                houses=doc.nodes.OfType<HouseNode>().Count();
                foreach(var path in doc.nodes.OfType<BoardwalkNode>().Where(path => !path.IsRailing))
                {
                    paths++;
                    if(path.points.Any(p=>p.target?.anchor=="edge"))branches++;
                }
            }
        }

        string measuredId;
        int measuredRevision;
        BuildingDocument measuredLayout;
        bool longEnough;

        public void PresentSlide(IslandGameSession game,bool reading,string shortId,float required)
        {
            var build=game.BuildingEditor;
            ObserveBuild(build,"long-slide");
            bool adjusting=!string.IsNullOrEmpty(shortId) && observedLayout?.Find(shortId) is SlideNode;
            if(adjusting && build.IsEditing)
            {
                if(measuredLayout!=observedLayout || measuredRevision!=observedRevision || measuredId!=shortId)
                {
                    measuredLayout=observedLayout;measuredRevision=observedRevision;measuredId=shortId;
                    longEnough=SlideReaches(build,shortId,required);
                }
                adjusting=!longEnough;
            }
            if(!build.IsEditing)
            {
                if(adjusting || firstSlide==null)
                    Show(adjusting ? "刚才一下就滑到底了。回建造里，把那条滑道往海上延一段吧。" :
                        "海边还缺点好玩的。去建造里搭个水滑梯吧。",reading ? game.NotebookView.CloseButton : game.Interface.BuildButton);
                else if(build.TryGetNodeObject(firstSlide.id,out var root) && !root.activeInHierarchy)
                    Show("滑梯还在施工。等它建好，再爬上梯顶试一趟。",reading ? game.NotebookView.CloseButton : null);
                else PromptPhoto(game,reading,"打开「滑向大海」开始录像，再爬上梯顶，沿滑道滑进海里。");
                return;
            }
            if(firstSlide==null)
            {
                if(build.IsPlacing && build.HeldItemDefinition?.id=="water-slide")
                    Show("梯脚就在指针这里。把它放在能走到的地方，让出口朝着海。",null,true);
                else Show("从建造手册的「泳池与设施」里挑一个水滑梯。",Card(build,"water-slide"));
                return;
            }
            if(adjusting)
            {
                var curve=build.GetComponent<WaterSlidePathEditor>();
                if(build.SelectedId!=shortId)Show("点一下刚才滑过的那座滑梯。",null);
                else if(!curve.IsEditing)Show("打开「编辑滑道」，看看末端能往哪里延伸。",curve.editSlide);
                else Show($"拖动末端控制点，把出口往海上延伸。看着面板里的长度，试试留出 {required:0.#} 米滑道。",null);
                return;
            }
            Show("保存滑道，回到岛上。去梯顶亲自试一趟吧。",build.close);
        }

        internal static bool SlideReaches(IslandBuildingEditor build,string id,float required) =>
            build.TryGetNodeObject(id,out var root) && root.GetComponentInChildren<WalkSlide>(true) is WalkSlide ride &&
            ride.PathLength>=required;

        public void PresentScenery(IslandGameSession game,bool reading,string page)
        {
            var build=game.BuildingEditor;
            ObserveBuild(build,page);
            bool shore=page=="shore-and-water";
            bool subjects=shore ? beachToy && waterToy : branches>=2 && houses>=3;
            if(!build.IsEditing)
            {
                if(subjects)PromptPhoto(game,reading,shore ? "沙滩上一个，海面上一个。找个能同时看见它们的角度，拍张照片。" :
                    "退远一点，从能看见三间水屋的方向取景。");
                else Show(shore ? "去岸边布置个玩水的地方吧。" : "去建造里看看，现有的栈道还能通向哪里？",
                    reading ? game.NotebookView.CloseButton : game.Interface.BuildButton);
                return;
            }
            if(subjects){Show("保存这次布置，去看看它们在镜头里是什么样。",build.close);return;}
            if(shore)
            {
                if(!beachToy)Show("挑个泳圈，放在露出水面的沙滩上。",Card(build,"blue-swim-ring"));
                else Show("再挑个泳圈，放到海面上。",Card(build,"blue-swim-ring"));
            }
            else if(paths==0)Show("先从沙滩铺一段通向海面的主栈道。",Card(build,"boardwalk"));
            else if(branches<2)Show(branches==0 ? "选中主栈道，从边缘拉出第一条支路。" : "再从栈道边缘拉出另一条支路。",null);
            else Show("选中栈道端点，接上水屋。让这组栈道通到三间屋子。",null);
        }

        void PromptPhoto(IslandGameSession game, bool reading, string line)
        {
            var build = game.BuildingEditor;
            if (build.IsEditing) Show("完成编辑，回到岛上取景。",build.close);
            else if (reading) Show(line,game.NotebookView.PhotoButton);
            else if (!game.Walking) Show("切回漫游，到现场找个好角度。",game.Interface.WalkButton);
            else Show(line,game.Interface.BookButton);
        }

        public void Present(IslandGameSession game)
        {
            var build = game.BuildingEditor;
            var session = build.Session;
            if (session == null) { gameObject.SetActive(false); return; }
            if (session != lastSession || revision != session.Revision)
            {
                lastSession = session;
                revision = session.Revision;
                var doc = session.Document;
                connected = HasConnectedHouse(doc);
            }
            if (!build.IsEditing)
            {
                Show(connected ? "沿着栈道走过去，就到我的第一间水屋了。拍张照留个纪念吧。" :
                    "打开建造工具，先挑一段木栈道。", connected ? game.Interface.BookButton : game.Interface.BuildButton);
                return;
            }
            if (connected)
            {
                Show("小屋接上了！把这次建造保存下来，再去拍张照片吧。", build.close);
                return;
            }
            var pathEditor = build.GetComponent<BoardwalkBuildingHandler>().boardwalkEditor;
            if (pathEditor.IsEditing && pathEditor.PlacingEndpoint)
                Show("这一头留在岸上，另一头往海里伸一点……就在这里落脚吧。", null,true);
            else if (pathEditor.IsEditing && build.inventoryPanel.activeSelf)
                Show("这间小屋正合适，从栈道尽头就能走进去。", Card(build,"starter-cottage"));
            else if (pathEditor.IsEditing && pathEditor.EndpointSelected)
                Show("栈道通到海上了。嗯，就把水屋接在这一头吧。", pathEditor.Controls.AttachHouseButton);
            else if (pathEditor.IsEditing)
                Show("先选栈道靠海的那个端点，小屋就有入口了。",pathEditor.Controls.editPointsTool);
            else if (build.IsPlacing && build.HeldItemDefinition?.id is "boardwalk" or "boardwalk-open")
                Show("从沙滩上迈出第一步吧。在岸边点一下，定下栈道的起点。",null,true);
            else
                Show("先铺一条木栈道，从沙滩一直走到水屋。", Card(build,"boardwalk") ?? build.PathsTool);
        }

        internal static bool HasConnectedHouse(BuildingDocument doc) =>
            doc != null && doc.nodes.OfType<BoardwalkNode>().Where(path => !path.IsRailing).Any(path => path.points.Any(p =>
                p.target?.anchor == "socket" && doc.nodes.OfType<HouseNode>().Any(h => doc.IsInside(p.target.targetId,h.id))));

        static Button Card(IslandBuildingEditor editor,string id)
        {
            if (!editor.inventoryPanel.activeInHierarchy) return null;
            foreach(Transform card in editor.inventoryOptionTemplate.transform.parent)
                if(card.gameObject.activeInHierarchy && card.name=="Create "+id) return card.GetComponent<Button>();
            return null;
        }

        void Show(string message, Button target, bool cursor=false, Vector2? worldPoint=null)
        {
            if(target && !target.gameObject.activeInHierarchy){gameObject.SetActive(false);return;}
            gameObject.SetActive(true);
            if(words.text!=message) words.text=message;
            var canvas=GetComponentInParent<Canvas>().rootCanvas;
            var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            Vector2 screen;
            bool below=false;
            if(target)
            {
                var r=(RectTransform)target.transform;
                screen=RectTransformUtility.WorldToScreenPoint(camera,r.TransformPoint(new Vector2(r.rect.center.x,r.rect.yMax)));
                below=screen.y+55*canvas.scaleFactor>Screen.height;
                if(below) screen=RectTransformUtility.WorldToScreenPoint(camera,r.TransformPoint(new Vector2(r.rect.center.x,r.rect.yMin)));
            }
            else if(worldPoint.HasValue) screen=worldPoint.Value;
            else if(cursor && Mouse.current!=null) screen=Mouse.current.position.ReadValue();
            else {arrow.gameObject.SetActive(false);return;}
            arrow.gameObject.SetActive(true);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,screen,camera,out var local);
            arrow.localRotation=Quaternion.Euler(0,0,below?180:0);
            arrow.anchoredPosition=local+Vector2.up*((below?-1:1)*(6+3*Mathf.Sin(Time.unscaledTime*4)));
        }
    }
}
