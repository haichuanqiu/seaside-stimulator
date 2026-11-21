using System.Linq;
using System;
using System.Globalization;
using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace CoralBayNext.Presentation
{
    public sealed class BoardwalkPathEditor:MonoBehaviour
    {
        public IslandBuildingEditor owner;
        [System.NonSerialized] public GameObject panel;
        [System.NonSerialized] public Button close,previous,next,insert,remove,apply,detach,returnToPrevious;
        [System.NonSerialized] public InputField x,y,z,width;
        [System.NonSerialized] public Text pointLabel;
        public bool IsEditing{get;private set;}
        int openedFrame;
        string editingId;int index;bool dragging,moved;Plane plane;Vector3 start,hitStart,preview;PathAnchorReference pendingAnchor;
        bool houseMenuOpen;
        struct PreviousPath { public string id; public int pointIndex; }
        readonly Stack<PreviousPath> previousPaths=new Stack<PreviousPath>();
        BuildingDocument previewDocument;
        public bool EndpointSelected=>IsEditing&&Current!=null&&(index==0||index==Current.points.Count-1);
        BoardwalkNode Current=>owner.Session?.Document.Find(editingId) as BoardwalkNode;
        bool BoundPoint=>Current?.points[index].target!=null;
        public void BindUI(){close.onClick.AddListener(owner.GetComponent<BoardwalkBuildingHandler>().PausePointEditing);previous.onClick.AddListener(()=>{index=Mathf.Max(0,index-1);Refresh();});next.onClick.AddListener(()=>{index=Mathf.Min(Current.points.Count-1,index+1);Refresh();});apply.onClick.AddListener(()=>Run(Apply));insert.onClick.AddListener(()=>Run(Insert));remove.onClick.AddListener(()=>Run(Remove));detach.onClick.AddListener(()=>Run(Detach));if(returnToPrevious)returnToPrevious.onClick.AddListener(ReturnToPrevious);panel.SetActive(false);}
        public void Begin(){if(!(owner.Session?.Document.Find(owner.SelectedId) is BoardwalkNode n))return;previousPaths.Clear();editingId=n.id;index=n.points[0].target==null?0:n.points.Count-1;IsEditing=true;openedFrame=Time.frameCount;panel.SetActive(true);Refresh();}
        public void SelectionChanged(){if(!IsEditing||editingId==owner.SelectedId)return;if(dragging)CancelDrag();editingId=owner.SelectedId;index=Current?.points[0].target==null?0:Current.points.Count-1;Refresh();}
        public void End(){if(dragging)CancelDrag();CloseHouseMenu();previousPaths.Clear();IsEditing=false;editingId=null;if(panel)panel.SetActive(false);if(owner&&owner.hierarchyToggle)owner.hierarchyToggle.interactable=true;}
        void ReturnToPrevious()
        {
            if(!IsEditing||owner.Session==null)return;
            while(previousPaths.Count>0)
            {
                var previousPath=previousPaths.Pop();
                if(!(owner.Session.Document.Find(previousPath.id) is BoardwalkNode path))continue;
                if(dragging)CancelDrag();CloseHouseMenu();
                owner.SelectNode(path.id);
                if(owner.SelectedId!=path.id)break;
                editingId=path.id;index=Mathf.Clamp(previousPath.pointIndex,0,path.points.Count-1);
                panel.SetActive(true);Refresh();owner.status.text="已返回上一条栈道，继续编辑路径。";return;
            }
            Refresh();
        }
        public void RefreshEndpointActions()
        {
            if(!IsEditing)return;
            owner.selectionActions.SetActive(true);owner.replaceToggle.gameObject.SetActive(true);owner.replaceToggle.interactable=EndpointSelected&&!BoundPoint;
            owner.replaceToggle.GetComponentInChildren<Text>().text="添加";owner.hierarchyToggle.interactable=false;
            if(!EndpointSelected||BoundPoint)CloseHouseMenu();
        }
        public void ToggleHouseMenu()
        {
            if(!EndpointSelected||BoundPoint)return;
            if(owner.inventoryPanel.activeSelf){CloseHouseMenu();return;}
            var handler=owner.GetComponent<HouseBuildingHandler>();if(!handler)return;
            owner.hierarchyPanel.SetActive(false);owner.inventoryPanel.SetActive(true);houseMenuOpen=true;
            owner.ShowInventoryChoices(handler.CanAttachToBoardwalk,definition=>CreateHouse((HouseDefinition)definition));
        }
        void CloseHouseMenu()
        {
            if(!houseMenuOpen)return;houseMenuOpen=false;
            if(owner){owner.inventoryPanel.SetActive(false);owner.BuildInventoryMenu();}
        }

        void CreateHouse(HouseDefinition definition)
        {
            try
            {
                if (!EndpointSelected || BoundPoint) return;
                var id = owner.GetComponent<HouseBuildingHandler>().AttachHouseToBoardwalk(definition, editingId, index);
                CloseHouseMenu();End();owner.SelectNode(id);owner.status.text="房屋已连接到栈道，请保存布局。";
            }
            catch(Exception error){owner.status.text=error.Message;}
        }
        void Run(Action action){try{action();Refresh();owner.status.text="栈道路径已更新，请保存布局。";}catch(Exception e){owner.RestorePreview();Refresh();owner.status.text=e.Message;}}
        static float Read(InputField f)=>float.Parse(f.text,CultureInfo.InvariantCulture);
        void Apply(){var id=editingId;var p=new Vector3(Read(x),Read(y),Read(z));float w=Read(width);var resolved=owner.Anchors.LocalPoints(Current)[index];owner.Session.Execute("编辑栈道",doc=>{var n=(BoardwalkNode)doc.Require(id);if(n.points[index].target!=null){if(Vector3.Distance(resolved,p)>.02f)throw new InvalidOperationException("此节点跟随目标，无法直接修改坐标。");}else BoardwalkAnchorGrowth.MovePoint(doc,id,index,p,null,owner.CreateAnchorResolver);n.width=w;});}
        void Insert()
        {
            var id=editingId;var resolved=owner.Anchors.LocalPoints(Current);int at=index;
            owner.Session.Execute("插入栈道节点",doc=>{
                var path=(BoardwalkNode)doc.Require(id);var points=path.points;if(points.Count>=24)throw new InvalidOperationException("最多 24 个节点。");
                var newPoint=BoardwalkPointData.Free(at+1<points.Count?(resolved[at]+resolved[at+1])*.5f:resolved[at]+Vector3.forward*1.5f);
                if(at+1<points.Count){string first=points[at].id,last=points[at+1].id;foreach(var other in doc.nodes)if(other is BoardwalkNode child)foreach(var point in child.points){var target=point.target;if(target==null||target.anchor!="edge"||target.targetId!=id||target.pointId!=first||target.endPointId!=last)continue;if(target.t<=.5f){target.endPointId=newPoint.id;target.t*=2;}else{target.pointId=newPoint.id;target.t=(target.t-.5f)*2;}}}
                points.Insert(at+1,newPoint);
            });index++;
        }
        void Remove(){if(BoundPoint)throw new InvalidOperationException("不能删除分支连接点。");var id=editingId;owner.Session.Execute("删除栈道节点",doc=>{var p=((BoardwalkNode)doc.Require(id)).points;if(p.Count<=2)throw new InvalidOperationException("至少保留两个节点。");p.RemoveAt(index);});index=Mathf.Min(index,Current.points.Count-1);}
        void Detach(){if(!BoundPoint)return;string id=editingId;var local=owner.Anchors.LocalPoints(Current)[index];owner.Session.Execute("解除节点绑定",doc=>{var point=((BoardwalkNode)doc.Require(id)).points[index];point.position=local;point.target=null;});}
        void Refresh()
        {
            if(!IsEditing||Current==null)return;index=Mathf.Clamp(index,0,Current.points.Count-1);var p=owner.Anchors.LocalPoints(Current)[index];pointLabel.text=$"节点 {index+1} / {Current.points.Count}"+(BoundPoint?" · 已连接":"");
            x.SetTextWithoutNotify(p.x.ToString("0.##",CultureInfo.InvariantCulture));y.SetTextWithoutNotify(p.y.ToString("0.##",CultureInfo.InvariantCulture));z.SetTextWithoutNotify(p.z.ToString("0.##",CultureInfo.InvariantCulture));width.SetTextWithoutNotify(Current.width.ToString("0.##",CultureInfo.InvariantCulture));
            detach.interactable=BoundPoint;
            while(previousPaths.Count>0&&!(owner.Session.Document.Find(previousPaths.Peek().id) is BoardwalkNode))previousPaths.Pop();
            if(returnToPrevious)returnToPrevious.gameObject.SetActive(previousPaths.Count>0);
            RefreshEndpointActions();
        }
        void Update()
        {
            if(!IsEditing||Current==null||openedFrame==Time.frameCount)return;var mouse=Mouse.current;if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){if(dragging)CancelDrag();else owner.GetComponent<BoardwalkBuildingHandler>().PausePointEditing();return;}if(mouse==null)return;
            var pointer=mouse.position.ReadValue();var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            if(dragging){if(mouse.leftButton.isPressed&&plane.Raycast(ray,out float d)){preview=start+ray.GetPoint(d)-hitStart;pendingAnchor=null;if(owner.TryFindAnchor(preview,editingId,out var target,out var snapped)){pendingAnchor=target;preview=snapped;}else preview=owner.AlignOnGround(preview,editingId,false,owner.Anchors.LocalPoints(Current).Where((_,i)=>i!=index).Select(owner.SelectedObject.TransformPoint));moved=(preview-start).sqrMagnitude>.0001f||pendingAnchor!=null;}if(mouse.leftButton.wasReleasedThisFrame)FinishDrag();return;}
            if(!mouse.leftButton.wasPressedThisFrame||(EventSystem.current&&EventSystem.current.IsPointerOverGameObject()))return;
            int closest=-1;float near=24;for(int i=0;i<Current.points.Count;i++){float distance=CurveScreenHandles.Distance(owner.sceneCamera,owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[i]),pointer);if(distance<near){near=distance;closest=i;}}
            var anchors=owner.Anchors.Anchors(Current);int best=-1;float greenDistance=Mathf.Min(near,16);for(int i=0;i<anchors.Count;i++){float distance=CurveScreenHandles.Distance(owner.sceneCamera,anchors[i].position,pointer);if(distance<greenDistance){greenDistance=distance;best=i;}}
            if(best>=0){CreateBranch(anchors[best]);return;}if(closest<0)return;
            index=closest;Refresh();if(BoundPoint)return;start=owner.SelectedObject.TransformPoint(owner.Anchors.LocalPoints(Current)[index]);plane=new Plane(Vector3.up,start);if(!plane.Raycast(ray,out float t))return;hitStart=ray.GetPoint(t);preview=start;previewDocument=null;moved=false;pendingAnchor=null;dragging=true;
        }
        void CreateBranch(PathAnchorResolver.Anchor anchor)
        {
            try
            {
                var source = Current;
                string parent = editingId, id = Guid.NewGuid().ToString("N");
                int parentIndex = index;
                float yaw = Mathf.Atan2(anchor.direction.x, anchor.direction.z) * Mathf.Rad2Deg;
                float parentScale = source.transform.scale;
                const float deckDrop = .02f;
                float verticalOffset = BoardwalkViewCurrent.DeckHeight * (parentScale - 1f) - deckDrop;
                var position = anchor.position + Vector3.up * verticalOffset;
                var connection = new PathAnchorReference
                {
                    targetId = parent, anchor = "edge", pointId = anchor.startId,
                    endPointId = anchor.endId, t = anchor.t, side = anchor.side,
                    offset = Vector3.up * (verticalOffset / parentScale)
                };
                owner.Session.Execute("创建栈道分支", doc => doc.nodes.Add(new BoardwalkNode
                {
                    id = id, parentId = source.parentId, name = "栈道分支",
                    definitionId = source.definitionId, width = source.width * parentScale,
                    transform = new NodeTransform { position = position, yaw = yaw },
                    points = new System.Collections.Generic.List<BoardwalkPointData>
                    {
                        new BoardwalkPointData { target = connection },
                        BoardwalkPointData.Free(Vector3.forward * 6)
                    }
                }));
                previousPaths.Push(new PreviousPath{id=parent,pointIndex=parentIndex});
                owner.SelectNode(id);SelectionChanged();owner.status.text="已创建分支，拖动末端调整路径；请保存。";
            }
            catch(Exception e){owner.status.text=e.Message;}
        }
        void FinishDrag(){dragging=false;previewDocument=null;if(!moved){owner.RestorePreview();Refresh();return;}var local=owner.SelectedObject.InverseTransformPoint(preview);var target=pendingAnchor;pendingAnchor=null;Run(()=>owner.Session.Execute("拖动栈道节点",doc=>{BoardwalkAnchorGrowth.MovePoint(doc,editingId,index,local,target,owner.CreateAnchorResolver);}));}
        void FixedUpdate()
        {
            if(!dragging||!IsEditing||Current==null||!owner.SelectedObject)return;
            var document=owner.Session.Document.Copy();
            try{BoardwalkAnchorGrowth.MovePoint(document,editingId,index,owner.SelectedObject.InverseTransformPoint(preview),pendingAnchor,owner.CreateAnchorResolver);
            AnchorReferenceValidation.Validate(document);}catch(InvalidOperationException){pendingAnchor=null;document=owner.Session.Document.Copy();BoardwalkAnchorGrowth.MovePoint(document,editingId,index,owner.SelectedObject.InverseTransformPoint(preview),null,owner.CreateAnchorResolver);}
            previewDocument=document;owner.PreviewDocument(document);var path=(BoardwalkNode)document.Require(editingId);var position=owner.CreateAnchorResolver(document).LocalPoints(path)[index];x.SetTextWithoutNotify(position.x.ToString("0.##",CultureInfo.InvariantCulture));y.SetTextWithoutNotify(position.y.ToString("0.##",CultureInfo.InvariantCulture));z.SetTextWithoutNotify(position.z.ToString("0.##",CultureInfo.InvariantCulture));
        }
        void CancelDrag(){dragging=false;previewDocument=null;owner.RestorePreview();Refresh();}
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!IsEditing||Current==null||!owner.SelectedObject||!owner.sceneCamera)return;
            var document=dragging&&previewDocument!=null?previewDocument:owner.Session.Document;
            var path=(BoardwalkNode)document.Require(editingId);var resolver=owner.CreateAnchorResolver(document);
            foreach(var anchor in resolver.Anchors(path))CurveScreenHandles.Draw(owner.sceneCamera,anchor.position,new Color(.55f,1,.35f),7,true);
            var points=resolver.LocalPoints(path);
            for(int i=0;i<path.points.Count;i++){var position=owner.SelectedObject.TransformPoint(points[i]);CurveScreenHandles.Draw(owner.sceneCamera,position,i==index?new Color(1,.75f,.2f):new Color(.3f,1,.8f),10);}
        }
    }
}
