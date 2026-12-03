using System.Linq;
using System;
using System.Globalization;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(IslandBuildingEditor))]
    public sealed class WaterSlidePathEditor : MonoBehaviour
    {
        [System.NonSerialized] public Button editSlide;
        [System.NonSerialized] public Button slideClose;
        [System.NonSerialized] public Button slidePrevious;
        [System.NonSerialized] public Button slideNext;

        [System.NonSerialized] public Button slideInsert;
        [System.NonSerialized] public Button slideRemove;
        [System.NonSerialized] public InputField slideX;
        [System.NonSerialized] public InputField slideY;
        [System.NonSerialized] public InputField slideZ;
        [System.NonSerialized] public InputField slideWidth;
        [System.NonSerialized] public Text slidePointLabel;
        [System.NonSerialized] public GameObject slidePanel;
        IslandBuildingEditor owner;
        int index;
        bool dragging, moved;
        CurveScreenHandles.HeightDrag height;
        Plane plane;
        Vector3 start, hitStart, preview;
        string editingId;
        SlideNode Current => owner.Session?.Document.Find(editingId) as SlideNode;
        public bool IsEditing => owner && slidePanel && slidePanel.activeSelf && Current != null;

        void Awake() { owner=GetComponent<IslandBuildingEditor>(); }
        public void BindUI()
        {
            owner=GetComponent<IslandBuildingEditor>();
            slidePanel.SetActive(false);
            editSlide.onClick.AddListener(Begin);
            slideClose.onClick.AddListener(()=>{ End(); owner.RefreshSelection(); });
            slidePrevious.onClick.AddListener(()=>{ index=Mathf.Max(0,index-1); Refresh(); });
            slideNext.onClick.AddListener(()=>{ if(Current!=null) index=Mathf.Min(Current.points.Count-1,index+1); Refresh(); });
            foreach (var field in new[]{slideX,slideY,slideZ,slideWidth})
                FieldCommit.Bind(field, () => IsEditing ? editingId + "/" + index : null, _ => Run(() => Apply(field)));
            slideInsert.onClick.AddListener(()=>Run(()=>index=SlidePathOperations.Insert(owner.Session,editingId,index)));
            slideRemove.onClick.AddListener(()=>Run(()=>index=SlidePathOperations.Remove(owner.Session,editingId,index)));
        }
        public void Begin()
        {
            Begin(lastEndpoint: false);
        }
        public void End()
        {
            if(dragging)Restore();
            dragging=false; editingId=null;
            if(owner && slidePanel)slidePanel.SetActive(false);
        }
        public void SelectionChanged() { if(editingId!=null && editingId!=owner.SelectedId)End(); }
        void Run(Action operation)
        {
            try { if(Current==null)return; operation(); Refresh(); owner.status.text="路径已更新，请保存布局。"; }
            catch(Exception e) { Restore(); owner.status.text=e.Message; }
        }
        static float Read(InputField field)=>float.Parse(field.text,CultureInfo.InvariantCulture);
        void Apply(InputField field)
        {
            var p = Current.points[index];
            float width = Current.width;
            float value = Read(field);
            if (field == slideX) p.x = value;
            else if (field == slideY) p.y = value;
            else if (field == slideZ) p.z = value;
            else width = value;
            SlidePathOperations.Apply(owner.Session,editingId,index,p,width);
        }
        void RefreshLength()
        {
            var ride=owner.SelectedObject ? owner.SelectedObject.GetComponentInChildren<WalkSlide>() : null;
            slidePointLabel.text=$"节点 {index+1}/{Current.points.Count}   ·   {((ride ? ride.PathLength : 0)):0.0} 米";
        }

        void Refresh()
        {
            if(!IsEditing)return;
            index=Mathf.Clamp(index,0,Current.points.Count-1);var p=Current.points[index];
            slidePrevious.interactable = index > 0;
            slideNext.interactable = index + 1 < Current.points.Count;
            slideRemove.interactable = Current.points.Count > 2;
            slideInsert.interactable = Current.points.Count < 24;
            RefreshLength();
            slideX.SetTextWithoutNotify(p.x.ToString("0.##",CultureInfo.InvariantCulture));
            slideY.SetTextWithoutNotify(p.y.ToString("0.##",CultureInfo.InvariantCulture));
            slideZ.SetTextWithoutNotify(p.z.ToString("0.##",CultureInfo.InvariantCulture));
            slideWidth.SetTextWithoutNotify(Current.width.ToString("0.##",CultureInfo.InvariantCulture));
        }
        void Update()
        {
            if(!IsEditing || Time.frameCount == openedFrame)return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){if(dragging){Restore();dragging=false;Refresh();}else{End();owner.RefreshSelection();}return;}
            if(!dragging && index>=0 && slideRemove.interactable && CurveScreenHandles.DeletePressed){slideRemove.onClick.Invoke();return;}
            var mouse=Mouse.current;if(mouse==null||!owner.SelectedObject)return;
            var pointer=mouse.position.ReadValue();var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            if(dragging)
            {
                if(mouse.leftButton.isPressed && (plane.Raycast(ray,out float distance)||height.Active))
                {
                    preview=height.Active?height.Position(start,pointer):owner.AlignOnGround(start+ray.GetPoint(distance)-hitStart,editingId,false,Current.points.Where((_,i)=>i!=index).Select(owner.SelectedObject.TransformPoint));moved=(preview-start).sqrMagnitude>.0001f;
                    var data=(SlideNode)Current.Copy();data.points[index]=owner.SelectedObject.InverseTransformPoint(preview);var position=data.points[index];slideX.SetTextWithoutNotify(position.x.ToString("0.##",CultureInfo.InvariantCulture));slideY.SetTextWithoutNotify(position.y.ToString("0.##",CultureInfo.InvariantCulture));slideZ.SetTextWithoutNotify(position.z.ToString("0.##",CultureInfo.InvariantCulture));
                    owner.SelectedObject.GetComponentInChildren<WaterSlideView>().Sync(data,owner.GetComponent<SlideBuildingHandler>().slideDefinition);
                    RefreshLength();
                }
                if(mouse.leftButton.wasReleasedThisFrame){dragging=false;if(moved)Run(()=>SlidePathOperations.MovePoint(owner.Session,editingId,index,owner.SelectedObject.InverseTransformPoint(preview)));else {Restore();Refresh();}}
                return;
            }
            if(!mouse.leftButton.wasPressedThisFrame||(EventSystem.current&&EventSystem.current.IsPointerOverGameObject()))return;
            int best=-1;float near=24;
            for(int i=0;i<Current.points.Count;i++){float distance=CurveScreenHandles.Distance(owner.sceneCamera,owner.SelectedObject.TransformPoint(Current.points[i]),pointer);if(distance<near){near=distance;best=i;}}
            if(height.Begin(owner.sceneCamera,owner.SelectedObject.TransformPoint(Current.points[index]),pointer))best=index;
            if(best<0)return;index=best;Refresh();start=owner.SelectedObject.TransformPoint(Current.points[index]);plane=new Plane(Vector3.up,start);
            if(!plane.Raycast(ray,out float hit) && !height.Active)return;hitStart=ray.GetPoint(hit);preview=start;moved=false;dragging=true;
        }
        void Restore()
        {
            if(Current!=null&&owner.SelectedObject)owner.SelectedObject.GetComponentInChildren<WaterSlideView>().Sync(Current,owner.GetComponent<SlideBuildingHandler>().slideDefinition);
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!IsEditing||!owner.sceneCamera||!owner.SelectedObject)return;
            height.Draw(owner.sceneCamera,dragging?preview:owner.SelectedObject.TransformPoint(Current.points[index]),dragging&&height.Active);
            for(int i=0;i<Current.points.Count;i++)CurveScreenHandles.Draw(owner.sceneCamera,dragging&&i==index?preview:owner.SelectedObject.TransformPoint(Current.points[i]),i==index?new Color(1,.75f,.2f):new Color(.3f,1,.8f),10);
        }
        private int openedFrame;

        internal void Begin(bool lastEndpoint)
        {
            if (owner.Session?.Document.Find(owner.SelectedId) is SlideNode slideNode)
            {
                editingId = slideNode.id;
                index = (lastEndpoint ? (slideNode.points.Count - 1) : 0);
                openedFrame = Time.frameCount;
                owner.propertiesPanel.SetActive(false);
                slidePanel.SetActive(true);
                owner.RefreshSelection();
                Refresh();
            }
        }
    }
}
