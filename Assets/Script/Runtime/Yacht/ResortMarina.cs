using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 public static GameObject CreateMarinaGeometry()=>YachtConfiguration.Current.CreateMarina();
 void EnsureMarina(){if(Marina()!=null)return;var data=YachtConfiguration.Copy(YachtConfiguration.Current.marinaDefinition);data.uid=null;data.owner=null;Add(MarinaKind,data.position,data.rotation,data.scale,null,null,data);}
 void SelectMarina(Placed marina){NavigateToPlacedItem(marina);}
 void EnterMarinaEditor(Placed marina){
  CloseSpecialEditor();EnterRoom(marina.go);selected=marina;selectionDepth=SelectionDepth.House;interior=false;floorPreview=false;yachtEditing=false;yachtSailing=false;yachtScroll=Vector2.zero;
  var bounds=new Bounds(marina.go.transform.position,Vector3.zero);foreach(var r in marina.go.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);target=bounds.center;distance=Mathf.Max(28,bounds.size.magnitude*1.6f);message="已选中游艇码头 · 右侧编辑位置，左侧选择航线";
 }
 bool DrawMarinaSidebar(float h){
  var marina=CurrentHouse();if(marina==null||marina.data.kind!=MarinaKind)return false;
  GUI.Label(new Rect(27,164,220,40),"游艇码头 · 航线与帆船",small);
  if(GUI.Button(new Rect(26,211,219,33),"返回上一级",button))NavigateEditorParent();
  var old=GUI.backgroundColor;GUI.backgroundColor=!yachtEditing?new Color(.25f,.65f,.58f):old;
  if(GUI.Button(new Rect(26,257,219,36),"码头 · 位置与尺寸",button)){NavigateToSceneNode(PlacedNode(marina.data.uid).id);}
  GUI.backgroundColor=yachtEditing?new Color(.25f,.65f,.58f):old;
  if(GUI.Button(new Rect(26,299,219,36),"航线 · "+yachtRoute.points.Count+" 个 Key",button)){NavigateToEditorLocation(new EditorLocation{node=PlacedNode(marina.data.uid).id,scope=EditorScope.Route});yachtSailing=false;}
  GUI.backgroundColor=old;
  if(GUI.Button(new Rect(26,341,219,36),"双体帆船 · 登船漫游",button))BoardYacht();
  GUI.Label(new Rect(28,h-235,215,85),"选中码头后编辑其航线\n参数与操作统一在右侧\n保存布局会一并保存码头与航线",small);return true;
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
  GUI.Label(new Rect(0,0,185,45),"码头整体位置与尺寸\n起点 / 终点始终跟随泊位",small);
  DrawGroupPositionSliders(marina,0,58);
  float angle=Mathf.Repeat(marina.data.rotation,360);GUI.Label(new Rect(0,305,185,24),"整体旋转  "+angle.ToString("F2")+"°",small);float next=FineSlider(new Rect(0,337,185,20),angle,0,360,false,null,"marinaRotation");
  if(Mathf.Abs(next-angle)>.00001f){BeginParameterChange();marina.data.rotation=next;marina.go.transform.rotation=Quaternion.Euler(0,next,0);SyncOwnedTransforms();}
  DrawHierarchyRepositionButton(new Rect(0,390,185,34));
  GUI.Label(new Rect(0,445,185,100),"重新拖动：鼠标移动，右键放下\n编辑位置：拖中心移动、角点缩放\n港口起终点随码头移动\n其他航点保持原位置\n停泊的帆船随泊位一起调整",small);
  GUI.EndScrollView();return true;
 }
}
}
