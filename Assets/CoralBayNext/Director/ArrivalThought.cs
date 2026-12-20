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
            Show(GameText.Get("ArrivalThought.PromptBookClose"), book.CloseButton);

        public void PresentWindow(IslandGameSession game, bool reading)
        {
            var build = game.BuildingEditor;
            var doc = build.Session?.Document;
            if (doc == null) { gameObject.SetActive(false); return; }
            if (HasWindow(build.SavedLayout))
            {
                PromptPhoto(game, reading, GameText.Get("ArrivalThought.PresentWindow"));
                return;
            }
            if (reading) { Show(GameText.Get("ArrivalThought.PresentWindow.2"),game.NotebookView.CloseButton); return; }
            if (build.IsEditing && HasWindow(doc))
            {
                Show(GameText.Get("ArrivalThought.PresentWindow.3"),build.close);
                return;
            }
            if (!build.IsEditing) { Show(GameText.Get("ArrivalThought.PresentWindow.4"),game.Interface.BuildButton); return; }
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
                Show(GameText.Get("ArrivalThought.PresentWindow.5"),null,worldPoint:position);
            }
            else if (!(doc.Find(nav.ActiveFloorId) is HouseFloorNode floor) || floor.index != 0)
                Show(GameText.Get("ArrivalThought.PresentWindow.6"),nav.nextFloor);
            else if (build.IsPlacing && build.HeldItemDefinition?.id=="villa-window")
                Show(GameText.Get("ArrivalThought.PresentWindow.7"),null,true);
            else
                Show(GameText.Get("ArrivalThought.PresentWindow.8"),Card(build,"villa-window") ?? build.DoorsTool);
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
                    ? GameText.Get("ArrivalThought.PresentSunset")
                    : GameText.Get("ArrivalThought.PresentSunset.2"));
                return;
            }
            if (reading) { Show(GameText.Get("ArrivalThought.PresentSunset.3"),game.NotebookView.CloseButton); return; }
            if (!build.IsEditing) { Show(GameText.Get("ArrivalThought.PresentSunset.4"),game.Interface.BuildButton); return; }
            if (HasUmbrella(build.Session?.Document))
                Show(GameText.Get("ArrivalThought.PresentSunset.5"),build.close);
            else if (!build.IsPlacing && build.GetComponent<HouseBuildingHandler>().houseNavigation.HouseId != null)
                Show(GameText.Get("ArrivalThought.PresentSunset.6"),null);
            else if (build.IsPlacing && build.HeldItemDefinition?.id=="sun-umbrella")
                Show(GameText.Get("ArrivalThought.PresentSunset.7"),null,true);
            else
                Show(GameText.Get("ArrivalThought.PresentSunset.8"),Card(build,"sun-umbrella") ?? build.FurnitureTool);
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
                    Show(adjusting ? GameText.Get("ArrivalThought.PresentSlide") :
                        GameText.Get("ArrivalThought.PresentSlide.2"),reading ? game.NotebookView.CloseButton : game.Interface.BuildButton);
                else if(build.TryGetNodeObject(firstSlide.id,out var root) && !root.activeInHierarchy)
                    Show(GameText.Get("ArrivalThought.PresentSlide.3"),reading ? game.NotebookView.CloseButton : null);
                else PromptPhoto(game,reading,GameText.Get("ArrivalThought.PresentSlide.4"));
                return;
            }
            if(firstSlide==null)
            {
                if(build.IsPlacing && build.HeldItemDefinition?.id=="water-slide")
                    Show(GameText.Get("ArrivalThought.PresentSlide.5"),null,true);
                else Show(GameText.Get("ArrivalThought.PresentSlide.6"),Card(build,"water-slide"));
                return;
            }
            if(adjusting)
            {
                var curve=build.GetComponent<SlideBuildingHandler>();
                if(build.SelectedId!=shortId)Show(GameText.Get("ArrivalThought.PresentSlide.7"),null);
                else if(!curve.IsEditing)Show(GameText.Get("ArrivalThought.PresentSlide.8"),null);
                else Show(GameText.Format("ArrivalThought.PresentSlide.9", required),null);
                return;
            }
            Show(GameText.Get("ArrivalThought.PresentSlide.10"),build.close);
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
                if(subjects)PromptPhoto(game,reading,shore ? GameText.Get("ArrivalThought.PresentScenery") :
                    GameText.Get("ArrivalThought.PresentScenery.2"));
                else Show(shore ? GameText.Get("ArrivalThought.PresentScenery.3") : GameText.Get("ArrivalThought.PresentScenery.4"),
                    reading ? game.NotebookView.CloseButton : game.Interface.BuildButton);
                return;
            }
            if(subjects){Show(GameText.Get("ArrivalThought.PresentScenery.5"),build.close);return;}
            if(shore)
            {
                if(!beachToy)Show(GameText.Get("ArrivalThought.PresentScenery.6"),Card(build,"blue-swim-ring"));
                else Show(GameText.Get("ArrivalThought.PresentScenery.7"),Card(build,"blue-swim-ring"));
            }
            else if(paths==0)Show(GameText.Get("ArrivalThought.PresentScenery.8"),Card(build,"boardwalk"));
            else if(branches<2)Show(branches==0 ? GameText.Get("ArrivalThought.PresentScenery.9") : GameText.Get("ArrivalThought.PresentScenery.10"),null);
            else Show(GameText.Get("ArrivalThought.PresentScenery.11"),null);
        }

        void PromptPhoto(IslandGameSession game, bool reading, string line)
        {
            var build = game.BuildingEditor;
            if (build.IsEditing) Show(GameText.Get("ArrivalThought.PromptPhoto"),build.close);
            else if (reading) Show(line,game.NotebookView.PhotoButton);
            else if (!game.Walking) Show(GameText.Get("ArrivalThought.PromptPhoto.2"),game.Interface.WalkButton);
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
                Show(connected ? GameText.Get("ArrivalThought.Present") :
                    GameText.Format("ArrivalThought.Present.2", GameText.Get("item.boardwalk")), connected ? game.Interface.BookButton : game.Interface.BuildButton);
                return;
            }
            if (connected)
            {
                Show(GameText.Get("ArrivalThought.Present.3"), build.close);
                return;
            }
            var pathEditor = build.GetComponent<BoardwalkBuildingHandler>().boardwalkEditor;
            if (pathEditor.IsEditing && pathEditor.PlacingEndpoint)
                Show(GameText.Get("ArrivalThought.Present.4"), null,true);
            else if (pathEditor.IsEditing && build.inventoryPanel.activeSelf)
                Show(GameText.Get("ArrivalThought.Present.5"), Card(build,"starter-cottage"));
            else if (pathEditor.IsEditing && pathEditor.EndpointSelected)
                Show(GameText.Get("ArrivalThought.Present.6"), pathEditor.Controls.AttachHouseButton);
            else if (pathEditor.IsEditing)
                Show(GameText.Get("ArrivalThought.Present.7"),pathEditor.Controls.editPointsTool);
            else if (build.IsPlacing && build.HeldItemDefinition?.id is "boardwalk" or "boardwalk-open")
                Show(GameText.Get("ArrivalThought.Present.8"),null,true);
            else
                Show(GameText.Format("ArrivalThought.Present.9", GameText.Get("item.boardwalk")), Card(build,"boardwalk") ?? build.PathsTool);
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
