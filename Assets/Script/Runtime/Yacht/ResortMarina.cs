using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 public static GameObject CreateMarinaGeometry()=>YachtConfiguration.Current.CreateMarina();
 void EnsureMarina(){if(Marina()!=null)return;var data=YachtConfiguration.Copy(YachtConfiguration.Current.marinaDefinition);data.uid=null;data.owner=null;Add(MarinaKind,data.position,data.rotation,data.scale,null,null,data);}
 void SelectMarina(Placed marina){NavigateToPlacedItem(marina);}
 void EnterMarinaEditor(Placed marina){
  CloseSpecialEditor();EnterRoom(marina.go);selected=marina;selectionDepth=SelectionDepth.House;interior=false;floorPreview=false;yachtEditing=false;yachtSailing=false;yachtScroll=Vector2.zero;
  var bounds=new Bounds(marina.go.transform.position,Vector3.zero);foreach(var r in marina.go.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);target=bounds.center;distance=Mathf.Max(28,bounds.size.magnitude*1.6f);message=global::Seaside.LocalizedText.Get("002138d1dd0576e3");
 }
 bool DrawMarinaSidebar(float h){
  var marina=CurrentHouse();if(marina==null||marina.data.kind!=MarinaKind)return false;
  GUI.Label(new Rect(27,164,220,40),global::Seaside.LocalizedText.Get("525bacead05e336d"),small);
  if(GUI.Button(new Rect(26,211,219,33),global::Seaside.LocalizedText.Get("2bab713fde4ebc53"),button))NavigateEditorParent();
  var old=GUI.backgroundColor;GUI.backgroundColor=!yachtEditing?new Color(.25f,.65f,.58f):old;
  if(GUI.Button(new Rect(26,257,219,36),global::Seaside.LocalizedText.Get("864c8cc980b17bea"),button)){NavigateToSceneNode(PlacedNode(marina.data.uid).id);}
  GUI.backgroundColor=yachtEditing?new Color(.25f,.65f,.58f):old;
  if(GUI.Button(new Rect(26,299,219,36),global::Seaside.LocalizedText.Get("132f0b9920bcf49c")+yachtRoute.points.Count+global::Seaside.LocalizedText.Get("e155cf3333ed6496"),button)){NavigateToEditorLocation(new EditorLocation{node=PlacedNode(marina.data.uid).id,scope=EditorScope.Route});yachtSailing=false;}
  GUI.backgroundColor=old;
  if(GUI.Button(new Rect(26,341,219,36),global::Seaside.LocalizedText.Get("322f7f4dfd3c3b8c"),button))BoardYacht();
  GUI.Label(new Rect(28,h-235,215,85),global::Seaside.LocalizedText.Get("358ad1a6c7fd60bc"),small);return true;
 }
 Matrix4x4 marinaBerthMatrix;bool marinaBerthReady;
 void SyncMarinaBerth(){
  var marina=Marina();if(marina==null)return;var current=marina.go.transform.localToWorldMatrix;var home=current.MultiplyPoint3x4(MarinaBerthLocal);
  if(marinaBerthReady&&current!=marinaBerthMatrix&&yacht&&!yachtSailing){
   var previousHome=marinaBerthMatrix.MultiplyPoint3x4(MarinaBerthLocal);
   // Only a boat still moored at the old berth follows the dock; a boat at sea stays there.
   if(Vector3.Distance(yacht.transform.position,previousHome)<.08f){var before=yacht.transform.position;var turn=current.rotation*Quaternion.Inverse(marinaBerthMatrix.rotation);yacht.transform.SetPositionAndRotation(home,turn*yacht.transform.rotation);if(walkMode&&walkBody&&yachtRider){walkController.enabled=false;walkBody.transform.position=home+turn*(walkBody.transform.position-before);walkController.enabled=true;walkYaw+=Mathf.DeltaAngle(0,turn.eulerAngles.y);UpdateWalkCamera();}}
  }
  marinaBerthMatrix=current;marinaBerthReady=true;
  if(yachtRoute!=null&&yachtRoute.points.Count>0&&yachtRoute.points[0]!=home){yachtRoute.points[0]=home;RefreshYachtLine();}
 }
 bool DrawMarinaPositionInspector(float x){
  var marina=CurrentHouse();if(marina==null)return false;
  hierarchyInspectorScroll=GUI.BeginScrollView(new Rect(x,235,205,Mathf.Max(180,Screen.height/UIScale-300)),hierarchyInspectorScroll,new Rect(0,0,185,620));
  GUI.Label(new Rect(0,0,185,45),global::Seaside.LocalizedText.Get("1a6c555077a614e1"),small);
  DrawGroupPositionSliders(marina,0,58);
  float angle=Mathf.Repeat(marina.data.rotation,360);GUI.Label(new Rect(0,305,185,24),global::Seaside.LocalizedText.Get("8972babbab45f003")+angle.ToString("F2")+"°",small);float next=FineSlider(new Rect(0,337,185,20),angle,0,360,false,null,"marinaRotation");
  if(Mathf.Abs(next-angle)>.00001f){BeginParameterChange();marina.data.rotation=next;marina.go.transform.rotation=Quaternion.Euler(0,next,0);SyncOwnedTransforms();}
  DrawHierarchyRepositionButton(new Rect(0,390,185,34));
  GUI.Label(new Rect(0,445,185,100),global::Seaside.LocalizedText.Get("5d53c0315be5d3fe"),small);
  GUI.EndScrollView();return true;
 }
}
}
