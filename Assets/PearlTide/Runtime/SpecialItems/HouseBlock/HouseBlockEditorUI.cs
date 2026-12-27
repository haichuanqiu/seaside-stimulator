using System.Globalization;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace PearlTide.Presentation
{
    public sealed class HouseBlockEditorUI : SpecialEditorUIView
    {
        public Button edit, close;
        public GameObject eavePanel;
        public Slider frontSlider, backSlider;
        public Text frontValue, backValue;
        IslandBuildingEditor owner;
        HouseBlockBuildingHandler handler;
        string editingId;
        bool dragging;
        int side;
        float startEave, preview;
        Vector3 hitStart, axis;
        Plane dragPlane;
        public bool Editing => editingId!=null && Current!=null && eavePanel && eavePanel.activeSelf;
        HouseBlockNode Current => owner ? owner.Session?.Document.Find(editingId) as HouseBlockNode : null;
        HouseBlockView View => owner&&owner.SelectedObject?owner.SelectedObject.GetComponentInChildren<HouseBlockView>():null;
        public override void Bind(IslandBuildingEditor editor,SpecialBuildingHandler special)
        {
            owner=editor;handler=(HouseBlockBuildingHandler)special;eavePanel.SetActive(false);
            edit.onClick.AddListener(()=>{editingId=owner.SelectedId;eavePanel.SetActive(true);owner.RefreshSelection();Refresh();});
            close.onClick.AddListener(()=>{End();owner.RefreshSelection();});
            frontSlider.onValueChanged.AddListener(value=>Apply(1,value));backSlider.onValueChanged.AddListener(value=>Apply(-1,value));Refresh();
        }
        public override void SetSelected(bool selected){base.SetSelected(selected);if(!selected)End();Refresh();}
        public void Refresh()
        {
            if(!owner)return;
            if(editingId!=null&&owner.SelectedId!=editingId)End();
            var n=owner.Session?.Document.Find(owner.SelectedId) as HouseBlockNode;
            edit.gameObject.SetActive(n!=null&&!n.coreOnly&&handler.Definition(n.definitionId).editableEaves);
            if(!Editing||dragging)return;Present(Current.frontEave,Current.backEave);
        }
        void Present(float front,float back)
        {
            frontSlider.SetValueWithoutNotify(front);backSlider.SetValueWithoutNotify(back);
            frontValue.text=GameText.Get("HouseBlockEditorUI.Present")+front.ToString("0.00",CultureInfo.InvariantCulture)+" m";
            backValue.text=GameText.Get("HouseBlockEditorUI.Present.2")+back.ToString("0.00",CultureInfo.InvariantCulture)+" m";
        }
        void Apply(int direction,float value)
        {
            if(!Editing)return;var id=editingId;
            owner.Session.Execute(GameText.Get("HouseBlockEditorUI.Apply"),doc=>{var n=(HouseBlockNode)doc.Find(id);if(direction>0)n.frontEave=value;else n.backEave=value;});Refresh();
        }
        public void End()
        {
            if(dragging&&owner.SelectedId==editingId&&View&&Current!=null)View.Sync(Current);
            dragging=false;editingId=null;if(eavePanel)eavePanel.SetActive(false);
        }
        internal bool CapturesDrag(Vector2 pointer)=>dragging || (View && PickHandle(pointer)!=0);
        int PickHandle(Vector2 pointer)
        {
            int best=0;float near=24;
            foreach(int direction in new[]{-1,1}){float distance=CurveScreenHandles.Distance(owner.sceneCamera,View.transform.TransformPoint(View.Handle(direction,Current)),pointer);if(distance<near){near=distance;best=direction;}}
            return best;
        }
        void OnDisable()=>End();
        void Update()
        {
            if(!Editing||!View)return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){End();owner.RefreshSelection();return;}
            var mouse=IslandPointer.current;if(mouse==null)return;var pointer=mouse.position.ReadValue();var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            if(dragging)
            {
                if(IslandPointer.Mobile && mouse.canceled){dragging=false;View.Sync(Current);Refresh();return;}
                if(mouse.leftButton.isPressed&&dragPlane.Raycast(ray,out float distance))
                {
                    preview=Mathf.Clamp(startEave+Vector3.Dot(ray.GetPoint(distance)-hitStart,axis)/View.transform.lossyScale.z,0,5);
                    var n=(HouseBlockNode)Current.Copy();if(side>0)n.frontEave=preview;else n.backEave=preview;View.Sync(n);Present(n.frontEave,n.backEave);
                }
                if(mouse.leftButton.wasReleasedThisFrame){dragging=false;Apply(side,preview);}return;
            }
            if(!mouse.leftButton.wasPressedThisFrame||(IslandPointer.OverUI))return;
            int best=PickHandle(pointer);
            if(best==0)return;side=best;axis=View.transform.forward*side;
            var normal=Vector3.Cross(axis,Vector3.Cross(owner.sceneCamera.transform.forward,axis));if(normal.sqrMagnitude<.001f)normal=View.transform.up;
            dragPlane=new Plane(normal.normalized,View.transform.TransformPoint(View.Handle(side,Current)));
            if(!dragPlane.Raycast(ray,out float hit))return;hitStart=ray.GetPoint(hit);startEave=preview=side>0?Current.frontEave:Current.backEave;dragging=true;
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!Editing||!View)return;
            var n=(HouseBlockNode)Current.Copy();if(dragging){if(side>0)n.frontEave=preview;else n.backEave=preview;}
            foreach(int direction in new[]{-1,1})CurveScreenHandles.Draw(owner.sceneCamera,View.transform.TransformPoint(View.Handle(direction,n)),new Color(.3f,1,.8f),12);
        }
    }
}


