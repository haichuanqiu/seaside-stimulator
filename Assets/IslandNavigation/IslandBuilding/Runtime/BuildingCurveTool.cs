using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CoralBay.Building {
 public sealed class BuildingCurveTool : MonoBehaviour {
  public BuildingEditor editor;
  public GameObject panel;
  public Text status;
  BuildingCurve curve;
  int selected, dragging = -1;
  Plane plane;
  Vector3 startHit, startPoint;
  string snapshot;
  string pendingAnchor;
  bool moved;
  Texture2D dot;
  public bool IsEditing => curve;
  public void Begin() {
   if (!editor || !editor.Selected) return;
   curve=editor.Selected.GetComponent<BuildingCurve>(); if(!curve)return;
   selected=string.IsNullOrEmpty(curve.data.parentId) ? 0 : curve.Count-1; dragging=-1; panel.SetActive(true); Refresh();
  }
  public void End() { if(dragging>=0 && curve) { curve.SetPoint(dragging,startPoint); dragging=-1; } curve=null; if(panel)panel.SetActive(false); }
  public void AddPoint() { if (!curve || curve.Count>=32)return; var undo=editor.CaptureCurveUndo(); var links=editor.CaptureBranchConnections(curve); curve.AddPoint(selected); editor.RestoreBranchConnections(curve,links); selected=Mathf.Min(selected+1,curve.Count-1); editor.CompleteCurveUndo(undo,true); Refresh(); }
  public void RemovePoint() { if(!curve || curve.Count<=2 || BoundStart())return; var undo=editor.CaptureCurveUndo(); var links=editor.CaptureBranchConnections(curve); curve.RemovePoint(selected); editor.RestoreBranchConnections(curve,links); selected=Mathf.Min(selected,curve.Count-1); editor.CompleteCurveUndo(undo,true); Refresh(); }
  public void RaisePoint() { ChangeHeight(.25f); }
  public void LowerPoint() { ChangeHeight(-.25f); }
  void ChangeHeight(float amount) { if(!curve || BoundStart())return; var undo=editor.CaptureCurveUndo(); curve.SetAnchorTarget(selected,null);curve.SetPoint(selected,curve.Point(selected)+Vector3.up*amount);editor.RefreshCurveLinksNow(); editor.CompleteCurveUndo(undo,true); Refresh(); }
  bool BoundStart() => curve && selected == 0 && !string.IsNullOrEmpty(curve.data.parentId);
  public bool IsDraggingPoint(BuildingCurve target,int index) => curve==target && dragging==index;
  public void Wider() { ChangeWidth(.25f); }
  public void Narrower() { ChangeWidth(-.25f); }
  void ChangeWidth(float amount) { if(!curve)return; var undo=editor.CaptureCurveUndo(); float before=curve.data.width; curve.SetWidth(before+amount); editor.CompleteCurveUndo(undo,!Mathf.Approximately(before,curve.data.width)); Refresh(); }
  void Refresh() { if(status && curve) status.text="节点 " + (selected+1) + " / " + curve.Count + "    高度 " + curve.WorldPoint(selected).y.ToString("F2") + " m\n宽度 " + curve.data.width.ToString("F2") + " m" + (BoundStart() || !string.IsNullOrEmpty(curve.AnchorTarget(selected)) ? " · 已连接" : !curve.isSlide ? " · 点＋添加分支" : " · 可吸附入口"); }
  public void HandleInput(Mouse mouse, Keyboard key, Vector2 pointer) {
   if(!curve || !editor.SceneCamera)return;
   if(key.escapeKey.wasPressedThisFrame) { if(dragging>=0) { curve.SetPoint(dragging,startPoint); dragging=-1; Refresh(); } else End(); return; }
   if(mouse.leftButton.wasPressedThisFrame && !(EventSystem.current && EventSystem.current.IsPointerOverGameObject())) {
    int best=-1; float distance=24;
    for(int i=0;i<curve.Count;i++) { var p=editor.SceneCamera.WorldToScreenPoint(curve.WorldPoint(i)); if(p.z<=0)continue; var d=Vector2.Distance(pointer,p); if(d<distance){distance=d;best=i;} }
    if(!curve.isSlide && editor.CurrentBoardwalk) {
     float anchorDistance=Mathf.Min(distance,16); bool found=false; var chosen=new BuildingEditor.BranchAnchor();
     foreach(var anchor in editor.BranchAnchors(curve)) { var p=editor.SceneCamera.WorldToScreenPoint(anchor.position); if(p.z<=0)continue; float d=Vector2.Distance(pointer,p); if(d<anchorDistance){anchorDistance=d;chosen=anchor;found=true;} }
     if(found) { editor.CreateBranch(curve,chosen); return; }
    }
    if(best<0)return;
    selected=best; if(BoundStart()){Refresh();return;} dragging=best; startPoint=curve.Point(best); var world=curve.WorldPoint(best); plane=new Plane(Vector3.up,world);
    var ray=editor.SceneCamera.ScreenPointToRay(pointer); if(!plane.Raycast(ray,out float t)){dragging=-1;return;} startHit=ray.GetPoint(t); snapshot=editor.CaptureCurveUndo();pendingAnchor=null; moved=false; Refresh();
   }
   if(dragging>=0 && mouse.leftButton.isPressed) {
    var ray=editor.SceneCamera.ScreenPointToRay(pointer); if(plane.Raycast(ray,out float t)) { var world=curve.transform.TransformPoint(startPoint+Vector3.up*curve.data.surfaceOffset)+ray.GetPoint(t)-startHit;pendingAnchor=null;if(editor.TrySnapAnchor(world,out var anchor)){world=anchor.Position;pendingAnchor=anchor.Item.id;}else if(dragging==0 || dragging==curve.Count-1)world=editor.SnapCurvePoint(curve,world); curve.SetPoint(dragging,curve.transform.InverseTransformPoint(world)-Vector3.up*curve.data.surfaceOffset); moved=(curve.Point(dragging)-startPoint).sqrMagnitude>.000001f; Refresh(); }
   }
   if(dragging>=0 && mouse.leftButton.wasReleasedThisFrame) { var previous=curve.AnchorTarget(dragging);if(moved || !string.IsNullOrEmpty(pendingAnchor))curve.SetAnchorTarget(dragging,pendingAnchor);bool changed=moved || previous!=curve.AnchorTarget(dragging);dragging=-1;editor.RefreshCurveLinksNow();editor.CompleteCurveUndo(snapshot,changed);snapshot=null;pendingAnchor=null;Refresh(); }
  }
  void OnGUI() {
   if(!curve || !editor || !editor.IsEditing || !editor.SceneCamera || Event.current.type!=EventType.Repaint)return;
   if(!dot){ const int size=32; dot=new Texture2D(size,size,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave}; var colors=new Color[size*size]; for(int y=0;y<size;y++)for(int x=0;x<size;x++){float d=Vector2.Distance(new Vector2(x+.5f,y+.5f),Vector2.one*size*.5f);colors[y*size+x]=new Color(1,1,1,Mathf.Clamp01(size*.5f-d));}dot.SetPixels(colors);dot.Apply(); }
   var old=GUI.color;
   foreach(var anchor in editor.SnapAnchors()) { var p=editor.SceneCamera.WorldToScreenPoint(anchor.Position);if(p.z<=0)continue;float y=Screen.height-p.y;GUI.color=new Color(.04f,.09f,.1f,.95f);GUI.DrawTexture(new Rect(p.x-8,y-8,16,16),dot);GUI.color=new Color(.3f,1,.8f);GUI.DrawTexture(new Rect(p.x-6,y-6,12,12),dot); }
   if(!curve.isSlide && editor.CurrentBoardwalk) foreach(var anchor in editor.BranchAnchors(curve)) { var a=editor.SceneCamera.WorldToScreenPoint(anchor.position); if(a.z<=0)continue; var y=Screen.height-a.y; GUI.color=new Color(.04f,.09f,.1f,.95f);GUI.DrawTexture(new Rect(a.x-9,y-9,18,18),dot);GUI.color=new Color(.55f,1,.35f);GUI.DrawTexture(new Rect(a.x-7,y-7,14,14),dot);GUI.color=Color.black; GUI.Label(new Rect(a.x-5,y-10,16,20),"+"); }
   for(int i=0;i<curve.Count;i++){var p=editor.SceneCamera.WorldToScreenPoint(curve.WorldPoint(i));if(p.z<=0)continue;float y=Screen.height-p.y;GUI.color=new Color(.04f,.09f,.1f,.95f);GUI.DrawTexture(new Rect(p.x-13,y-13,26,26),dot);GUI.color=i==selected?new Color(1,.75f,.2f):new Color(.3f,1,.8f);GUI.DrawTexture(new Rect(p.x-10,y-10,20,20),dot);}
   GUI.color=old;
  }
  void OnDestroy(){if(dot)Destroy(dot);}
 }
}
