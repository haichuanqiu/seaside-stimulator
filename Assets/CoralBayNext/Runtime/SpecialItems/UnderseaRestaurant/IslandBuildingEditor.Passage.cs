using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        PassageLandings SelectedPassage(out ItemNode host)
        {
            host = Session?.Document.Find(SelectedId) as ItemNode;
            return editing && !placing && host != null && DefinitionForNode(host) is PassageDefinition definition
                ? definition.edgeProvider as PassageLandings : null;
        }

        void DrawPassageLandings()
        {
            if (Event.current.type != EventType.Repaint || !sceneCamera) return;
            var anchors = SelectedPassage(out var host);
            if (!anchors) return;
            foreach (var key in PassageLandings.Keys)
                CurveScreenHandles.Draw(sceneCamera,anchors.Position(host,key),new Color(.2f,1f,.8f),8,true);
        }

        bool PickPassageLanding()
        {
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || transformHandlesDragging ||
                (EventSystem.current && EventSystem.current.IsPointerOverGameObject())) return false;
            var anchors = SelectedPassage(out var host);
            if (!anchors) return false;
            var pointer = mouse.position.ReadValue();
            var key = PassageLandings.Keys.OrderBy(k=>CurveScreenHandles.Distance(sceneCamera,anchors.Position(host,k),pointer)).First();
            if (CurveScreenHandles.Distance(sceneCamera,anchors.Position(host,key),pointer)>12f) return false;
            if(key=="upper")
            {
                CloseInventoryPanels();
                inventoryPanel.SetActive(true);
                ShowInventoryChoices(IsPassageCurve,d=>Run(()=>InstallPassageCurve(host.id,d)));
                status.text=GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding");
                return true;
            }
            var occupied = PassagePart.Occupant(Session.Document,host.id,key);
            if (occupied != null) { SelectNode(occupied.id); return true; }
            CloseInventoryPanels();
            inventoryPanel.SetActive(true);
            ShowInventoryChoices(d=>d is UnderwaterBuildingDefinition && d.HasTag("underwater-buildings"),
                d=>Run(()=>AttachAtLanding(host.id,key,(UnderwaterBuildingDefinition)d)));
            status.text = (key=="upper" ? GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding.2") : GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding.3"))+GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding.4");
            return true;
        }

        static bool IsPassageCurve(BuildingDefinition d)=>d is BezierStairDefinition && d is not WaterSlideDefinition {withLanding:true} ||
            d is BoardwalkDefinition {curveKind:BezierPathKind.Ribbon,heightMode:PathHeightMode.FixedHeight} deck &&
            !deck.placementRailing && !deck.placementDeck;

        void InstallPassageCurve(string hostId,BuildingDefinition definition)
        {
            if(!IsPassageCurve(definition))return;
            string id=System.Guid.NewGuid().ToString("N");
            Session.Execute(GameText.Get("IslandBuildingEditor.Passage.InstallPassageCurve"),doc=>
            {
                var host=(ItemNode)doc.Require(hostId);
                var landings=(PassageLandings)DefinitionForNode(host).edgeProvider;
                foreach(var old in doc.Children(hostId).Where(n=>n is BezierStairNode || n is BoardwalkNode {IsRailing:false}).ToArray())
                    Layout.RemoveFromDocument(doc,old.id);
                var start=landings.Position(host,"lower");
                var end=landings.Position(host,"upper");
                var pose=new NodeTransform{position=start};
                if(definition is BezierStairDefinition)
                {
                    bool chute=definition is WaterSlideDefinition;
                    if(chute)(start,end)=(end,start);
                    BezierStairNode stair=chute ? new SlideNode{definitionId=definition.id} : new BezierStairNode();
                    stair.id=id;stair.parentId=hostId;pose.position=start;stair.transform=pose;
                    stair.startAnchor=new StairEdgeAnchor{hostId=hostId,edgeKey=chute?"upper":"lower",heightOffset=chute?-.27f:0f};
                    stair.endAnchor=new StairEdgeAnchor{hostId=hostId,edgeKey=chute?"lower":"upper",heightOffset=chute?-.27f:0f};
                    var span=end-start;
                    stair.path.SetControlPoints(new[]{Vector3.zero,span/3,2*span/3,span});
                    doc.nodes.Add(stair);
                }
                else if(definition is BoardwalkDefinition type)
                {

                    var deck=new BoardwalkNode{id=id,parentId=hostId,definitionId=type.id,transform=pose};
                    deck.points[0].target=new PathAnchorReference{anchor="socket",targetId=hostId,pointId="passage-lower"};
                    deck.points[1].target=new PathAnchorReference{anchor="socket",targetId=hostId,pointId="passage-upper"};
                    doc.nodes.Add(deck);
                    FitPassageWidth(deck,host,landings);

                }
            });
            CloseInventoryPanels();
            SelectNode(id);
            if (SelectedId == id) ActiveCurve?.Tool.SelectLastEndpoint();
        }

        static void FitPassageWidth(SpatialNode curve,ItemNode host,PassageLandings landings)
        {
            float width=landings.clearWidth*host.dimensions.x*host.transform.scale;
            float local=Mathf.Clamp(width/host.transform.scale,.8f,5f);
            curve.transform.scale=width/local;
            if(curve is BezierStairNode stair)stair.width=local;
            else ((BoardwalkNode)curve).PathAdjustment=local;
        }

        void AttachAtLanding(string hostId,string key,UnderwaterBuildingDefinition definition)
        {
            string id=null;
            Session.Execute(GameText.Get("IslandBuildingEditor.Passage.AttachAtLanding"),doc=>
            {
                var host=(ItemNode)doc.Require(hostId);
                if (PassagePart.Occupant(doc,hostId,key)!=null)
                    throw new System.InvalidOperationException(GameText.Get("IslandBuildingEditor.Passage.AttachAtLanding.message"));
                var anchors=(PassageLandings)DefinitionForNode(host).edgeProvider;
                var yaw=host.transform.yaw+(key=="upper"?180f:0f);
                var position=anchors.Position(host,key)-Quaternion.Euler(0,yaw,0)*definition.entranceLocal;
                id=Layout.AddAttachedItem(doc,definition,host.parentId,position,yaw,out var entrance);
                ((ItemNode)doc.Require(entrance)).AddPart(new PassageLandingLink(hostId,key));
            });
            CloseInventoryPanels();
            SelectNode(id);
        }
    }
}
