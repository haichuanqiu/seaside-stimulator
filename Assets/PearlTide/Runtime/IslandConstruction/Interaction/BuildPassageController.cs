using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class BuildPassageController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildPassageController(IslandBuildingEditor _owner) => this._owner = _owner;

        PassageLandings SelectedPassage(out ItemNode host)
        {
            host = _owner.Session?.Document.Find(_owner.SelectedId) as ItemNode;
            return _owner.editing && !_owner.placing && host != null && _owner.DefinitionForNode(host) is PassageDefinition definition
                ? definition.edgeProvider as PassageLandings : null;
        }

        internal void DrawPassageLandings()
        {
            var anchors = SelectedPassage(out var host);
            if (!anchors) return;
            foreach (var key in PassageLandings.Keys)
                _owner.DrawConnectionPoint(anchors.Position(host,key));
        }

        internal bool PickPassageLanding(Vector2 pointer)
        {
            var anchors = SelectedPassage(out var host);
            if (!anchors) return false;
            var key = PassageLandings.Keys.OrderBy(k=>CurveScreenHandles.Distance(_owner.sceneCamera,anchors.Position(host,k),pointer)).First();
            if (CurveScreenHandles.Distance(_owner.sceneCamera,anchors.Position(host,key),pointer)>12f) return false;
            if(key=="upper")
            {
                _owner.OpenConnectionChoices(IslandBuildingEditor.IsPassageCurve,d=>InstallPassageCurve(host.id,d));
                _owner.status.text=GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding");
                return true;
            }
            var occupied = PassagePart.Occupant(_owner.Session.Document,host.id,key);
            if (occupied != null) { _owner.SelectNode(occupied.id); return true; }
            _owner.OpenConnectionChoices(d=>d is UnderwaterBuildingDefinition && d.HasTag("underwater-buildings"),
                d=>AttachAtLanding(host.id,key,(UnderwaterBuildingDefinition)d));
            _owner.status.text = (key=="upper" ? GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding.2") : GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding.3"))+GameText.Get("IslandBuildingEditor.Passage.PickPassageLanding.4");
            return true;
        }

        void InstallPassageCurve(string hostId,BuildingDefinition definition)
        {
            if(!IslandBuildingEditor.IsPassageCurve(definition))return;
            string id=System.Guid.NewGuid().ToString("N");
            _owner.Session.Execute(GameText.Get("IslandBuildingEditor.Passage.InstallPassageCurve"),doc=>
            {
                var host=(ItemNode)doc.Require(hostId);
                var landings=(PassageLandings)_owner.DefinitionForNode(host).edgeProvider;
                foreach(var old in doc.Children(hostId).Where(n=>n is BezierStairNode || n is BoardwalkNode {IsRailing:false}).ToArray())
                    _owner.Layout.RemoveFromDocument(doc,old.id);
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
                    BuildCurveEdgesController.FitPassageWidth(deck,host,landings);

                }
            });
            _owner.ToolsFeature.CloseInventoryPanels();
            _owner.SelectNode(id);
            if (_owner.SelectedId == id) _owner.ActiveCurve?.Tool.SelectLastEndpoint();
        }

        void AttachAtLanding(string hostId,string key,UnderwaterBuildingDefinition definition)
        {
            string id=null;
            _owner.Session.Execute(GameText.Get("IslandBuildingEditor.Passage.AttachAtLanding"),doc=>
            {
                var host=(ItemNode)doc.Require(hostId);
                if (PassagePart.Occupant(doc,hostId,key)!=null)
                    throw new System.InvalidOperationException(GameText.Get("IslandBuildingEditor.Passage.AttachAtLanding.message"));
                var anchors=(PassageLandings)_owner.DefinitionForNode(host).edgeProvider;
                var yaw=host.transform.yaw+(key=="upper"?180f:0f);
                var position=anchors.Position(host,key)-Quaternion.Euler(0,yaw,0)*definition.entranceLocal;
                id=_owner.Layout.AddAttachedItem(doc,definition,host.parentId,position,yaw,out var entrance);
                ((ItemNode)doc.Require(entrance)).AddPart(new PassageLandingLink(hostId,key));
            });
            _owner.ToolsFeature.CloseInventoryPanels();
            _owner.SelectNode(id);
        }
    }
}
