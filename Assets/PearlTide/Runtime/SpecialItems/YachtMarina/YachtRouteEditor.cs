using System.Linq;
using System;
using System.Globalization;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace PearlTide.Presentation
{
    [RequireComponent(typeof(IslandBuildingEditor))]
    public sealed class YachtRouteEditor : MonoBehaviour
    {
        IslandBuildingEditor owner;YachtEditorUI ui;string editingId;int index;bool dragging;Vector3 preview;
        NatureDiscoveryPoint[] fishSchools=Array.Empty<NatureDiscoveryPoint>();
        bool hierarchyWasVisible;
        YachtNode Current=>owner&&owner.Session!=null?owner.Session.Document.Find(editingId) as YachtNode:null;
        public bool IsEditing=>ui&&ui.pathPanel&&ui.pathPanel.activeSelf&&Current!=null;
        void Awake()=>owner=GetComponent<IslandBuildingEditor>();
        public void Bind(YachtEditorUI view)
        {
            owner=GetComponent<IslandBuildingEditor>();ui=view;ui.pathPanel.SetActive(false);
            ui.editPath.onClick.AddListener(Begin);ui.close.onClick.AddListener(()=>{End();owner.RefreshSelection();});
            ui.previous.onClick.AddListener(()=>{index=Mathf.Max(0,index-1);Refresh();});ui.next.onClick.AddListener(()=>{if(Current!=null)index=Mathf.Min(Current.points.Count-1,index+1);Refresh();});
            foreach (var field in new[]{ui.x,ui.z,ui.speed})
                FieldCommit.Bind(field, () => IsEditing ? editingId + "/" + index : null, _ => Run(() => Apply(field)));
            ui.insert.onClick.AddListener(()=>Run(Insert));ui.remove.onClick.AddListener(()=>Run(Remove));
        }
        internal void Begin()
        {
            if(!(owner.Session?.Document.Find(owner.SelectedId) is YachtNode))return;
            editingId=owner.SelectedId;index=0;
            var island=IslandController.Instance;var environment=island?island.EnvironmentManager:null;
            fishSchools=environment?environment.GetFishSchools():Array.Empty<NatureDiscoveryPoint>();
            if(owner.hierarchyToggle){hierarchyWasVisible=owner.hierarchyToggle.gameObject.activeSelf;owner.hierarchyToggle.gameObject.SetActive(false);}
            owner.propertiesPanel.SetActive(false);ui.pathPanel.SetActive(true);owner.RefreshSelection();Refresh();
        }
        public void End()
        {
            bool wasEditing=editingId!=null;dragging=false;editingId=null;fishSchools=Array.Empty<NatureDiscoveryPoint>();
            if(ui&&ui.pathPanel)ui.pathPanel.SetActive(false);
            if(wasEditing&&owner){if(owner.hierarchyToggle)owner.hierarchyToggle.gameObject.SetActive(hierarchyWasVisible);}
        }
        public void SelectionChanged(){if(editingId!=null&&editingId!=owner.SelectedId)End();}
        void Run(Action action){try{if(Current==null)return;action();Refresh();owner.status.text=GameText.Get("YachtRouteEditor.Run");}catch(Exception e){owner.status.text=e.Message;}}
        float Number(InputField f)=>float.Parse(f.text,CultureInfo.InvariantCulture);
        void Apply(InputField field)
        {
            float value = Number(field);
            owner.Session.Execute(GameText.Get("YachtRouteEditor.Apply"), doc =>
            {
                var route = (YachtNode)doc.Require(editingId);
                if (field == ui.speed) route.speed = value;
                else if (index > 0)
                {
                    var point = route.points[index];
                    if (field == ui.x) point.x = value; else point.z = value;
                    route.points[index] = point;
                }
            });
        }
        void Insert(){var berthLocal=owner.SelectedObject.InverseTransformPoint(Point(0));berthLocal.y=0;owner.Session.Execute(GameText.Get("ui.addWaypoint"),d=>{var n=(YachtNode)d.Require(editingId);if(n.points.Count>=100)throw new InvalidOperationException(GameText.Get("YachtRouteEditor.Insert.message"));var a=index==0?berthLocal:n.points[index];var b=index+1<n.points.Count?n.points[index+1]:a+Vector3.forward*10;n.points.Insert(index+1,(a+b)*.5f);});index++;}
        void Remove(){if(index==0)throw new InvalidOperationException(GameText.Get("YachtRouteEditor.Remove.message"));owner.Session.Execute(GameText.Get("ui.deleteWaypoint"),d=>{var n=(YachtNode)d.Require(editingId);if(n.points.Count<=2)throw new InvalidOperationException(GameText.Get("YachtRouteEditor.Remove.message2"));n.points.RemoveAt(index);});index=Mathf.Min(index,Current.points.Count-1);}
        void Refresh(){if(!IsEditing)return;index=Mathf.Clamp(index,0,Current.points.Count-1);var p=index==0?owner.SelectedObject.InverseTransformPoint(Point(0)):Current.points[index];ui.pointLabel.text=index==0?GameText.Get("ui.departure"):GameText.Get("YachtRouteEditor.Refresh")+(index+1)+" / "+Current.points.Count;ui.x.SetTextWithoutNotify(p.x.ToString("0.##",CultureInfo.InvariantCulture));ui.z.SetTextWithoutNotify(p.z.ToString("0.##",CultureInfo.InvariantCulture));ui.speed.SetTextWithoutNotify(Current.speed.ToString("0.##",CultureInfo.InvariantCulture));ui.x.interactable=ui.z.interactable=index>0;}
        Vector3 Point(int i){var root=owner.SelectedObject;if(i==0){return root.GetComponentInChildren<YachtView>(true).BerthPosition;}return root.TransformPoint(Current.points[i]);}
        internal bool CapturesDrag(Vector2 pixel)=>dragging || (owner.SelectedObject && PickPoint(pixel)>0);
        int PickPoint(Vector2 pointer)
        {
            int best=-1;float near=24;for(int i=0;i<Current.points.Count;i++){float distance=CurveScreenHandles.Distance(owner.sceneCamera,Point(i),pointer);if(distance<near){near=distance;best=i;}}
            return best;
        }
        void Update()
        {
            if(!IsEditing||!owner.SelectedObject)return;var mouse=IslandPointer.current;if(mouse==null)return;
            if(Keyboard.current?.escapeKey.wasPressedThisFrame==true){End();owner.RefreshSelection();return;}
            var pointer=mouse.position.ReadValue();var ray=owner.sceneCamera.ScreenPointToRay(pointer);
            if(IslandPointer.Mobile && mouse.canceled){dragging=false;return;}
            if(dragging){var plane=new Plane(Vector3.up,Point(index));if(plane.Raycast(ray,out var distance))preview=owner.AlignOnGround(ray.GetPoint(distance),editingId,false,Current.points.Where((_,i)=>i!=index&&i>0).Select(owner.SelectedObject.TransformPoint));if(mouse.leftButton.wasReleasedThisFrame){dragging=false;var p=owner.SelectedObject.InverseTransformPoint(preview);p.y=0;Run(()=>owner.Session.Execute(GameText.Get("YachtRouteEditor.Update"),d=>((YachtNode)d.Require(editingId)).points[index]=p));}return;}
            if(!mouse.leftButton.wasPressedThisFrame||(IslandPointer.OverUI))return;
            int best=PickPoint(pointer);
            if(best<0)return;index=best;Refresh();if(index>0){preview=Point(index);dragging=true;}
        }
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!IsEditing||!owner.sceneCamera||!owner.SelectedObject)return;
            // The fish live underwater, but their horizontal navigation areas are drawn at
            // the route's water level so the editor can see them from above the sea.
            float surfaceHeight=Point(0).y;
            foreach(var school in fishSchools)
            {
                if(!school)continue;var center=school.transform.position;center.y=surfaceHeight;float radius=school.WorldRadius;
                var previous=center+Vector3.right*radius;const int segments=64;
                for(int n=1;n<=segments;n++)
                {
                    float angle=n*Mathf.PI*2/segments;var next=center+new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                    DrawWorldLine(previous,next,new Color(1,.75f,.2f,.9f),2);previous=next;
                }
            }
            for(int i=0;i<Current.points.Count;i++)
            {
                var a=dragging&&i==index?preview:Point(i);int j=(i+1)%Current.points.Count;var b=dragging&&j==index?preview:Point(j);
                DrawWorldLine(a,b,new Color(.25f,1,.8f),2);
                if(owner.sceneCamera.WorldToScreenPoint(a).x>owner.DockScreenEdge+5)
                    CurveScreenHandles.Draw(owner.sceneCamera,a,i==index?new Color(1,.75f,.2f):new Color(.3f,1,.8f),10);
            }
        }
        void DrawWorldLine(Vector3 a,Vector3 b,Color lineColor,float width)
        {
            var sa=owner.sceneCamera.WorldToScreenPoint(a);var sb=owner.sceneCamera.WorldToScreenPoint(b);if(sa.z<=0||sb.z<=0)return;
            float edge=owner.DockScreenEdge;
            if(sa.x<=edge && sb.x<=edge)return;
            if(sa.x<edge)sa=Vector3.Lerp(sa,sb,(edge-sa.x)/(sb.x-sa.x));
            if(sb.x<edge)sb=Vector3.Lerp(sb,sa,(edge-sb.x)/(sa.x-sb.x));
            var p=new Vector2(sa.x,Screen.height-sa.y);var q=new Vector2(sb.x,Screen.height-sb.y);var old=GUI.matrix;var color=GUI.color;
            GUI.color=lineColor;GUIUtility.RotateAroundPivot(Mathf.Atan2(q.y-p.y,q.x-p.x)*Mathf.Rad2Deg,p);GUI.DrawTexture(new Rect(p.x,p.y,Vector2.Distance(p,q),width),Texture2D.whiteTexture);GUI.matrix=old;GUI.color=color;
        }
    }
}
