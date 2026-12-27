using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal sealed class BuildItemShapesController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildItemShapesController(IslandBuildingEditor _owner) => this._owner = _owner;

        string shapeItemId;
        WalkLadder ladderEdit;
        Vector3 ladderA,ladderB,grabPosition,grabWorld;
        Plane ladderPlane;
        int selectedLadderHandle;
        CurveScreenHandles.HeightDrag ladderHeight;

        int ladderHandle;
        internal OutlineEditTool Outline { get; private set; }
        internal bool Dragging => ladderHandle != 0 || Outline?.Dragging == true || water.Active || air.Active;

        readonly BuildHeightGrip<CurvedPool> water = new(10, "IslandBuildingEditor.ItemShapes.EditWaterLevel",
            pool => pool.WaterHandle, pool => pool.WaterLevel, (pool, value) => pool.SetWaterLevel(value),
            (pool, point) => pool.transform.InverseTransformPoint(point).y,
            (node, value) => node.RequirePart<PoolPart>().waterLevel = value);

        readonly BuildHeightGrip<PlatformAir> air = new(12, "IslandBuildingEditor.PlatformAir.EditPlatformAir",
            volume => volume.Top, volume => volume.Height, (volume, value) => volume.SetHeight(value),
            (volume, point) => volume.Height + (point.y - volume.Top.y),
            (node, value) => node.RequirePart<DryVolumePart>().height = value);

        void HeightTargets(out CurvedPool pool, out PlatformAir volume)
        {
            pool = null;
            volume = null;
            var selected = _owner.SelectedObject;
            if (!_owner.editing || _owner.placing || !selected) return;
            var node = _owner.Session.Document.Find(_owner.SelectedId);
            if (node is ItemNode basin && basin.Has<PoolPart>()) pool = selected.GetComponentInChildren<CurvedPool>();
            if (node?.HasPart<DryVolumePart>() == true) volume = selected.GetComponentInChildren<PlatformAir>();
        }

        internal bool CapturesDrag(Vector2 pixel)
        {
            if(Dragging || Outline?.Hits(pixel)==true)return true;
            HeightTargets(out var pool,out var volume);
            var camera=_owner.sceneCamera;
            if(water.Hits(camera,pool,pixel) || air.Hits(camera,volume,pixel))return true;
            return ladderEdit && (CurveScreenHandles.Distance(camera,ladderEdit.StartPoint,pixel)<=IslandPointer.HitRadius(14) ||
                CurveScreenHandles.Distance(camera,ladderEdit.Landing,pixel)<=IslandPointer.HitRadius(14) ||
                selectedLadderHandle!=0 && ladderHeight.HitsArrow(camera,selectedLadderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing,pixel));
        }

        internal bool EditHeights()
        {
            if (Outline?.Dragging == true || ladderHandle != 0) return false;
            HeightTargets(out var pool, out var volume);
            if (air.Active && !volume) air.Cancel();
            return water.Edit(_owner.sceneCamera, _owner.Session, _owner.SelectedId, pool) ||
                air.Edit(_owner.sceneCamera, _owner.Session, _owner.SelectedId, volume);
        }

        internal void DrawHeights()
        {
            if (Event.current.type != EventType.Repaint || !_owner.sceneCamera) return;
            HeightTargets(out var pool, out var volume);
            water.Draw(_owner.sceneCamera, pool);
            if (volume) volume.DrawBounds(_owner.sceneCamera);
            air.Draw(_owner.sceneCamera, volume);
        }

        internal void ResetItemShape()
        {
            CancelItemShapeDrag();
            Outline=null;ladderEdit=null;shapeItemId=null;selectedLadderHandle=0;
        }
        internal bool CancelItemShapeDrag()
        {
            if(water.Cancel() || air.Cancel())return true;
            if(Outline?.Dragging==true){Outline.Cancel();return true;}
            if(ladderHandle==0)return false;
            ladderHandle=0;
            if(ladderEdit && _owner.Session?.Document.Find(shapeItemId) is ItemNode item)ladderEdit.Apply(item.RequirePart<LadderPart>().start,item.RequirePart<LadderPart>().landing);
            return true;
        }

        internal bool UpdateItemShape()
        {
            if(shapeItemId!=_owner.SelectedId)
            {
                ResetItemShape();
                shapeItemId=_owner.SelectedId;
                if(_owner.Session.Document.Find(_owner.SelectedId) is ItemNode item && _owner.SelectedObject)
                {
                    if(item.Has<FurniturePathPart>() && _owner.ordinaryProperties.OutlineEditorOpen &&
                        _owner.SelectedObject.GetComponentInChildren<CurvedFurniture>() is CurvedFurniture furniture)
                    {
                        _owner.status.text=string.Empty;
                        void Commit(PlatformOutline path,float width) =>
                            _owner.Session.Execute(GameText.Get("Furniture.change"),doc=>{
                                var part=((ItemNode)doc.Require(item.id)).RequirePart<FurniturePathPart>();
                                part.shape=path.Copy();
                                part.width=width;
                            });
                        Outline=new OutlineEditTool(_owner,item.id,furniture.transform,
                            (node,path)=>furniture.Build(path,node.RequirePart<FurniturePathPart>().width),
                            (node,path)=>Commit(path,node.RequirePart<FurniturePathPart>().width))
                        {
                            EditHeight=furniture.EditHeight,
                            ResizeWidth=(width,commit)=>{
                                var path=((ItemNode)_owner.Session.Document.Require(item.id)).RequirePart<FurniturePathPart>().shape;
                                if(commit)Commit(path,width);else furniture.Build(path,width);
                            }
                        };
                    }
                    if(item.Has<WindowOutlinePart>() && _owner.ordinaryProperties.OutlineEditorOpen)
                    {
                        var window=_owner.SelectedObject.GetComponentInChildren<BezierWindow>();
                        if(window)
                        {
                            var cutter=window.GetComponent<RuntimeNegativeSpace>();
                            var wall=cutter.Target;
                            if(!wall && HouseWallPlacement.TryFindWall(_owner,item,_owner.SelectedObject.transform,out var part))
                                wall=part.GetComponent<RuntimeCutSurface>();
                            bool Fits(PlatformOutline shape)
                            {
                                var host=cutter.Target ? cutter.Target : wall;
                                return host && host.FitsWindowOutline(window.transform,shape.WindowPoints());
                            }
                            Outline=new OutlineEditTool(_owner,item.id,window.transform,
                            (n,shape)=>window.Apply(shape,true),
                            (n,shape)=>_owner.Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape"),doc=>((ItemNode)doc.Require(n.id)).RequirePart<OutlinePart>().shape =shape),true,Fits,directions=>(cutter.Target ? cutter.Target : wall)?.WindowSlideDirections(window.transform,directions));
                        }
                        _owner.status.text=string.Empty;
                    }
                    if(item.Has<BathPart>() && _owner.ordinaryProperties.OutlineEditorOpen &&
                        _owner.SelectedObject.GetComponentInChildren<SoakingBath>() is SoakingBath bath)
                        Outline=new OutlineEditTool(_owner,item.id,bath.Frame,
                            (n,shape)=>{bath.Build(shape);_owner.RefreshFloorOpening(item.id);},
                            (n,shape)=>_owner.Session.Execute("浴缸轮廓",doc=>
                                ((ItemNode)doc.Require(n.id)).RequirePart<BathPart>().shape=shape.Copy())) { EditHeight=0f };
                    if(item.Has<PoolPart>() && _owner.ordinaryProperties.OutlineEditorOpen)
                    {
                        _owner.status.text=string.Empty;
                        var pool=_owner.SelectedObject.GetComponentInChildren<CurvedPool>();
                        if(pool)Outline=new OutlineEditTool(_owner,item.id,pool.Frame,
                            (n,shape)=>{pool.Apply(shape);_owner.RefreshNegativeSpaces();},
                            (n,shape)=>_owner.Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.3"),doc=>{
                                var basin=(ItemNode)doc.Require(n.id);
                                basin.EditShape(doc,()=>basin.RequirePart<OutlinePart>().shape =shape);
                            }));
                    }
                    if(item.Has<PlatformPart>() && _owner.ordinaryProperties.OutlineEditorOpen)
                    {
                        _owner.status.text=string.Empty;
                        var deck=_owner.SelectedObject.GetComponentInChildren<RuntimeCutSurface>();
                        if(deck) Outline=new OutlineEditTool(_owner,item.id,deck.transform,
                            (n,shape)=>
                            {
                                deck.SetOutline(shape);
                                _owner.SyncPlatformChain(_owner.Session.Document,n.id);
                                if (n.Get<DryVolumePart>() is { } dry) deck.GetComponent<PlatformAir>().Apply(shape,dry.height);
                            },
                            (n,shape)=>_owner.Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.4"),doc=>
                            {
                                ((ItemNode)doc.Require(n.id)).RequirePart<OutlinePart>().shape =shape;
                            }));
                    }
                    if(item.Has<LadderPart>())
                    {
                        ladderEdit=_owner.SelectedObject.GetComponentInChildren<WalkLadder>();
                        _owner.status.text=string.Empty;
                    }
                }
            }
            if(Outline!=null)return Outline.UpdateOutline(false);
            if(!ladderEdit || _owner.Session.Document.Find(shapeItemId) is not ItemNode ladder)return false;
            var mouse=IslandPointer.current;var pointer=mouse.position.ReadValue();
            if(ladderHandle==0)
            {
                if(!mouse.leftButton.wasPressedThisFrame || (IslandPointer.OverUI))return false;
                float da=CurveScreenHandles.Distance(_owner.sceneCamera,ladderEdit.StartPoint,pointer);
                float db=CurveScreenHandles.Distance(_owner.sceneCamera,ladderEdit.Landing,pointer);
                bool arrow=selectedLadderHandle!=0 && ladderHeight.Begin(_owner.sceneCamera,
                    selectedLadderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing,pointer);
                if(!arrow && Mathf.Min(da,db)>IslandPointer.HitRadius(14))return false;
                ladderHandle=arrow?selectedLadderHandle:(da<db?1:2);
                selectedLadderHandle=ladderHandle;
                ladderA=ladder.RequirePart<LadderPart>().start;ladderB=ladder.RequirePart<LadderPart>().landing;
                grabWorld=ladderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing;
                ladderHeight.Begin(_owner.sceneCamera,grabWorld,pointer,arrow || Keyboard.current?.shiftKey.isPressed==true);
                ladderPlane=new Plane(Vector3.up,grabWorld);
                var ray=_owner.sceneCamera.ScreenPointToRay(pointer);
                if(!ladderPlane.Raycast(ray,out float distance) && !ladderHeight.Active){ladderHandle=0;return true;}
                grabPosition=ray.GetPoint(distance);
            }
            var dragRay=_owner.sceneCamera.ScreenPointToRay(pointer);
            if(ladderPlane.Raycast(dragRay,out float hit) || ladderHeight.Active)
            {
                var delta=dragRay.GetPoint(hit)-grabPosition;
                var local=ladderEdit.transform.InverseTransformPoint(ladderHeight.Active?ladderHeight.Position(grabWorld,pointer):grabWorld+delta);
                if(local.sqrMagnitude<10000)
                {
                    if(ladderHandle==1){local.y=Mathf.Min(local.y,ladderB.y-.25f);ladderA=local;}
                    else {local.y=Mathf.Max(local.y,ladderA.y+.25f);ladderB=local;}
                    ladderEdit.Apply(ladderA,ladderB);
                }
            }
            if(mouse.leftButton.wasReleasedThisFrame)
            {
                ladderHandle=0;
                if(ladderA!=ladder.RequirePart<LadderPart>().start || ladderB!=ladder.RequirePart<LadderPart>().landing)
                    _owner.Session.Execute(GameText.Get("IslandBuildingEditor.ItemShapes.UpdateItemShape.6"),doc=>{var n=(ItemNode)doc.Require(ladder.id);n.RequirePart<LadderPart>().start=ladderA;n.RequirePart<LadderPart>().landing=ladderB;});
            }
            return true;
        }
        internal void DrawItemShape()
        {
            if(!_owner.editing || _owner.placing || !_owner.sceneCamera || !_owner.SelectedObject || shapeItemId!=_owner.SelectedId || Event.current.type!=EventType.Repaint)return;
            if(Outline!=null && _owner.portUI && _owner.portUI.toolDock.gameObject.activeInHierarchy)
            {
                var dock=_owner.portUI.toolDock;
                float left=dock.TransformPoint(dock.rect.max).x;
                GUI.BeginGroup(new Rect(left,0,Screen.width-left,Screen.height));
                GUI.BeginGroup(new Rect(-left,0,Screen.width,Screen.height));
                try{Outline.DrawOutline();}
                finally{GUI.EndGroup();GUI.EndGroup();}
            }
            else Outline?.DrawOutline();
            if(!ladderEdit)return;
            CurveScreenHandles.Draw(_owner.sceneCamera,ladderEdit.StartPoint,selectedLadderHandle==1?Color.yellow:Color.cyan,8);
            CurveScreenHandles.Draw(_owner.sceneCamera,ladderEdit.Landing,selectedLadderHandle==2?Color.yellow:Color.cyan,8);
            if(selectedLadderHandle!=0)ladderHeight.Draw(_owner.sceneCamera,
                selectedLadderHandle==1?ladderEdit.StartPoint:ladderEdit.Landing,ladderHandle!=0 && ladderHeight.Active);
        }
    }
}
