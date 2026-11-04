using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 [SerializeField] SceneHierarchy sceneHierarchy=new SceneHierarchy();
 string hierarchyFocus="island",hierarchySelection,hierarchyPlacementParent;
 bool hierarchyLegacy;
 readonly Dictionary<string,GameObject> primitiveObjects=new Dictionary<string,GameObject>();
 int HierarchyItemCount=>sceneHierarchy?.nodes.Count(n=>n.type==SceneNodeKind.Item)??objects.Count;
 SceneNode GraphNode(string id)=>sceneHierarchy.Find(id);
 SceneNode PlacedNode(string uid)=>string.IsNullOrEmpty(uid)?null:sceneHierarchy.nodes.Find(n=>n.placedUid==uid);
 SceneNode NewNode(SceneNodeKind type,string parent,string name,string id=null){var node=new SceneNode{id=id??Guid.NewGuid().ToString("N"),parent=parent,name=name,type=type};sceneHierarchy.nodes.Add(node);sceneHierarchy.Invalidate();return node;}
 void ReconcileSceneHierarchy(){
  if(sceneHierarchy==null)sceneHierarchy=new SceneHierarchy();if(sceneHierarchy.nodes==null)sceneHierarchy.nodes=new List<SceneNode>();
  if(GraphNode("island")==null)NewNode(SceneNodeKind.Island,null,"海岛","island");
  if(!sceneHierarchy.nodes.Any(n=>n.type==SceneNodeKind.Region))NewNode(SceneNodeKind.Region,"island","默认区","region:default");
  string region=GraphNode("region:default")?.type==SceneNodeKind.Region?"region:default":sceneHierarchy.nodes.First(n=>n.type==SceneNodeKind.Region).id;
  var imported=new HashSet<string>();
  var live=new HashSet<string>(objects.Select(p=>p.data.uid));
  var stale=sceneHierarchy.nodes.Where(n=>!string.IsNullOrEmpty(n.houseOwner)&&!live.Contains(n.houseOwner)||!string.IsNullOrEmpty(n.placedUid)&&!live.Contains(n.placedUid)||!string.IsNullOrEmpty(n.sourceUid)&&!live.Contains(n.sourceUid)).Select(n=>n.id).ToHashSet();
  sceneHierarchy.nodes.RemoveAll(n=>stale.Contains(n.id));sceneHierarchy.Invalidate();
  foreach(var n in sceneHierarchy.nodes)if(stale.Contains(n.parent))n.parent=region;
  // Repair default houses saved before their preset declared building navigation.
  foreach(var p in objects){
   if(p.data.kind!=0||p.data.preset!="default-house")continue;
   var node=PlacedNode(p.data.uid);if(node==null||node.type!=SceneNodeKind.Item||!string.IsNullOrEmpty(node.interaction))continue;
   node.type=SceneNodeKind.Layer;node.interaction="building";node.sourceUid=null;
   var body=GraphNode("body:"+p.data.uid)??NewNode(SceneNodeKind.Item,node.id,"主体物品","body:"+p.data.uid);body.sourceUid=p.data.uid;
   foreach(var child in sceneHierarchy.Children(node.id).ToArray())if(child.type==SceneNodeKind.Primitive&&child.sourceUid==p.data.uid)child.parent=body.id;
   sceneHierarchy.Invalidate();
  }
  foreach(var p in objects){if(PlacedNode(p.data.uid)!=null)continue;var definition=ResortContentLibrary.Current.Get(ResortContentLibrary.Current.PresetFor(p.data));
   bool special=!string.IsNullOrEmpty(definition.hierarchyInteraction);var node=NewNode(special?SceneNodeKind.Layer:SceneNodeKind.Item,region,p.data.seaPlatform?"海上平台":p.data.generatedHouse?p.data.generatedHouseName:p.data.assembly?.name??definition.name,"placed:"+p.data.uid);node.placedUid=p.data.uid;node.interaction=definition.hierarchyInteraction;imported.Add(p.data.uid);
   if(special){var body=NewNode(SceneNodeKind.Item,node.id,"主体物品","body:"+p.data.uid);body.sourceUid=p.data.uid;}else node.sourceUid=p.data.uid;
  }
  foreach(var p in objects){if(!imported.Contains(p.data.uid))continue;var node=PlacedNode(p.data.uid);if(node==null||node.parent!=region)continue;var owner=PlacedNode(p.data.owner);if(owner==null||owner.id==node.id||sceneHierarchy.Descendant(owner.id,node.id))continue;
   // Existing specialised ownership is imported once. User-authored graph parenting wins.
   if(!node.poseEdited&&sceneHierarchy.CanMove(node.id,owner.id))node.parent=owner.id;
   if((p.data.kind==31||p.data.seaPlatform)&&FindItem(owner.placedUid)?.data.kind==0)node.houseExterior=true;
  }
  ReconcileHouseScopes();
  if(GraphNode(hierarchyFocus)==null)hierarchyFocus="island";if(GraphNode(hierarchySelection)==null)hierarchySelection=null;
 }
 string TransformPath(Transform root,Transform part){if(part==root)return ".";var result=new List<string>();for(var t=part;t!=root;t=t.parent){if(!t)return null;int ordinal=0;foreach(Transform sibling in t.parent){if(sibling==t)break;if(sibling.name==t.name)ordinal++;}result.Add(Uri.EscapeDataString(t.name)+"@"+ordinal);}result.Reverse();return string.Join("/",result);}
 Transform ResolvePart(SceneNode node){var source=FindItem(node.sourceUid);if(source==null)return null;var t=source.go.transform;if(node.partPath==".")return t;foreach(var segment in (node.partPath??"").Split('/')){int split=segment.LastIndexOf('@');if(split<0)return null;string name=Uri.UnescapeDataString(segment.Substring(0,split));if(!int.TryParse(segment.Substring(split+1),out int index))return null;Transform next=null;foreach(Transform child in t)if(child.name==name&&index--==0){next=child;break;}if(!next)return null;t=next;}return t;}
 void ExpandItemPrimitives(SceneNode node){
  if(node==null||node.type!=SceneNodeKind.Item||string.IsNullOrEmpty(node.sourceUid))return;var source=FindItem(node.sourceUid);if(source==null)return;
  foreach(var renderer in source.go.GetComponentsInChildren<MeshRenderer>(true)){if(renderer.GetComponent<SupportedWallFootprint>()||renderer.GetComponent<TextMesh>())continue;var filter=renderer.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;string path=TransformPath(source.go.transform,renderer.transform);if(sceneHierarchy.nodes.Any(n=>n.sourceUid==node.sourceUid&&n.partPath==path&&n.type==SceneNodeKind.Primitive))continue;var leaf=NewNode(SceneNodeKind.Primitive,node.id,renderer.name);leaf.sourceUid=node.sourceUid;leaf.partPath=path;leaf.position=renderer.transform.localPosition;leaf.angles=renderer.transform.localEulerAngles;leaf.localScale=renderer.transform.localScale;}
 }
 void RebindHierarchyPrimitives(){primitiveObjects.Clear();foreach(var tag in UnityEngine.Object.FindObjectsByType<HierarchyPrimitiveIdentity>(FindObjectsInactive.Include,FindObjectsSortMode.None))if(tag.owner==this&&!string.IsNullOrEmpty(tag.nodeId))primitiveObjects[tag.nodeId]=tag.gameObject;}
 void ClearHierarchyPrimitives(){foreach(var go in primitiveObjects.Values)if(go){go.SetActive(false);Destroy(go);}primitiveObjects.Clear();}
 void ApplyHierarchyPrimitives(){foreach(var n in sceneHierarchy.nodes.Where(n=>n.type==SceneNodeKind.Primitive)){
  if(n.primitive>=0){if(!primitiveObjects.TryGetValue(n.id,out var go)||!go){go=GameObject.CreatePrimitive((PrimitiveType)n.primitive);go.name=n.name;var identity=go.AddComponent<HierarchyPrimitiveIdentity>();identity.owner=this;identity.nodeId=n.id;go.GetComponent<Renderer>().sharedMaterial=ResortContentLibrary.Current.primitiveMaterial;primitiveObjects[n.id]=go;}go.SetActive(!n.hidden);go.transform.SetPositionAndRotation(n.position,Quaternion.Euler(n.angles));go.transform.localScale=n.localScale;}
  else{var t=ResolvePart(n);if(!t)continue;if(n.poseEdited){t.localPosition=n.position;t.localEulerAngles=n.angles;t.localScale=n.localScale;}if(n.hidden){var r=t.GetComponent<Renderer>();if(r)r.enabled=false;var c=t.GetComponent<Collider>();if(c)c.enabled=false;}}
 }}
 void RestoreSceneHierarchy(SceneHierarchy hierarchy){ClearHierarchyPrimitives();sceneHierarchy=hierarchy??new SceneHierarchy();hierarchySelection=null;hierarchyFocus="island";hierarchyLegacy=false;ReconcileSceneHierarchy();sceneHierarchy.Validate();BindHierarchyOwners();ApplyHierarchyPrimitives();RecordGraphTransforms();}
 void BindHierarchyOwners(){foreach(var p in objects){var node=PlacedNode(p.data.uid);if(node==null)continue;Placed owner=null;for(var cursor=GraphNode(node.parent);cursor!=null;cursor=GraphNode(cursor.parent)){if(!string.IsNullOrEmpty(cursor.placedUid)){var candidate=FindItem(cursor.placedUid);if(candidate!=null&&IsContainer(candidate.data.kind)){owner=candidate;break;}}}p.data.owner=owner?.data.uid;}}
 // Scene editing stops at the outermost item. Composition remains an asset concern.
 SceneNode SceneEditorSelection(SceneNode node){if(node==null)return null;var result=node;for(var p=GraphNode(node.parent);p!=null;p=GraphNode(p.parent))if(p.type==SceneNodeKind.Item)result=p;return result.type==SceneNodeKind.Primitive?null:result;}
 SceneNode SceneEditorScope(SceneNode node){node=SceneEditorSelection(node);return node!=null&&node.type==SceneNodeKind.Item?GraphNode(node.parent):node??GraphNode("island");}
 List<SceneNode> SceneEditorChildren(string scope)=>sceneHierarchy.Children(scope).Where(n=>!n.hidden&&n.type!=SceneNodeKind.Primitive&&!(n.type==SceneNodeKind.Item&&string.IsNullOrEmpty(n.placedUid)&&!string.IsNullOrEmpty(n.sourceUid))&&SceneEditorSelection(n)==n).ToList();
 bool SceneEditorVisibleItem(Placed item){var node=PlacedNode(item.data.uid);return node==null||SceneEditorSelection(node)==node;}
 bool IsBuildingLayer(SceneNode node)=>node!=null&&node.type==SceneNodeKind.Layer&&node.interaction=="building"&&!string.IsNullOrEmpty(node.placedUid);
 void ActivateSceneNode(string id){NavigateToSceneNode(id);}
 void SelectGraphNode(string id){NavigateToSceneNode(id);}
 internal void OpenBuildingHierarchy(string uid){EnterContainerEditor(FindItem(uid));}
 internal void OpenMarinaHierarchy(string uid){var item=FindItem(uid);if(item!=null)EnterMarinaEditor(item);}
 internal void OpenCurveHierarchy(string uid){var item=FindItem(uid);SelectPlacedItemEditor(item);if(item!=null&&item.data.kind==2)slideCurveEditor=uid;}
 internal void OpenObjectHierarchy(string uid){SelectPlacedItemEditor(FindItem(uid));}
 SceneNode CreateGraphNode(SceneNodeKind type,string name){ReconcileSceneHierarchy();var parent=GraphNode(hierarchyFocus);if(parent==null||!SceneHierarchy.Accepts(parent.type,type))throw new InvalidOperationException("当前节点不能包含此类型");Remember();var node=NewNode(type,parent.id,name);node.position=target;SelectGraphNode(node.id);return node;}
 void AddGraphPrimitive(PrimitiveType type){var parent=GraphNode(hierarchyFocus);if(parent==null||parent.type!=SceneNodeKind.Item)return;Remember();var node=NewNode(SceneNodeKind.Primitive,parent.id,type.ToString());node.primitive=(int)type;node.position=target;node.localScale=Vector3.one;ApplyHierarchyPrimitives();hierarchySelection=node.id;}
 bool ValidGraphDestination(SceneNode node,SceneNode parent){if(node==null||parent==null)return false;if(!sceneHierarchy.CanMove(node.id,parent.id))return false;return node.type!=SceneNodeKind.Primitive||node.primitive>=0||node.sourceUid==parent.sourceUid;}
 void ReparentGraphNode(string id,string parent){if(!ValidGraphDestination(GraphNode(id),GraphNode(parent)))throw new InvalidOperationException("该素体属于原物品，请移动物品本身或在组合中新增素体");sceneHierarchy.Move(id,parent);var node=GraphNode(id);node.poseEdited=true;BindHierarchyOwners();SynchronizeHouseAssignment(node,GraphNode(parent));}
 void FinishGraphPlacement(Placed p){ReconcileSceneHierarchy();var n=PlacedNode(p.data.uid);if(n==null)return;var parent=GraphNode(hierarchyPlacementParent);if(parent!=null&&sceneHierarchy.CanMove(n.id,parent.id)){sceneHierarchy.Move(n.id,parent.id);n.poseEdited=true;BindHierarchyOwners();}hierarchyPlacementParent=null;}
 Vector3 GraphPosition(SceneNode node){var p=FindItem(!string.IsNullOrEmpty(node.placedUid)?node.placedUid:node.sourceUid);return p!=null?p.go.transform.position:node.position;}
 void TransformGraphNode(SceneNode node,Vector3 position,float angle,float size){
  if(node==null||node.type==SceneNodeKind.Region||node.type==SceneNodeKind.Island)return;size=Mathf.Clamp(size,.05f,20);var oldPosition=GraphPosition(node);float oldAngle=node.angles.y,oldSize=node.localScale.x;var native=FindItem(!string.IsNullOrEmpty(node.placedUid)?node.placedUid:(node.type==SceneNodeKind.Item?node.sourceUid:null));if(native!=null){oldAngle=native.data.rotation;oldSize=native.data.scale;}
  var turn=Quaternion.Euler(0,angle-oldAngle,0);float ratio=size/Mathf.Max(.0001f,oldSize);Func<Vector3,Vector3> point=p=>position+turn*((p-oldPosition)*ratio);
  var descendants=sceneHierarchy.nodes.Where(n=>sceneHierarchy.Descendant(n.id,node.id)).ToList();var affected=new HashSet<string>(descendants.Where(n=>!string.IsNullOrEmpty(n.placedUid)).Select(n=>n.placedUid));
  if(native!=null)affected.Add(native.data.uid);
  if(native!=null&&native.data.kind==MarinaKind)affected.RemoveWhere(id=>FindItem(id)?.data.kind==YachtKind);
  foreach(var id in affected){var p=FindItem(id);if(p==null)continue;p.data.position=point(p.go.transform.position);p.data.rotation+=angle-oldAngle;p.data.scale*=ratio;p.go.transform.SetPositionAndRotation(p.data.position,Quaternion.Euler(0,p.data.rotation,0));p.go.transform.localScale=ItemScale(p.data);}
  foreach(var n in descendants){if(n.type==SceneNodeKind.Primitive){if(n.primitive>=0){n.position=point(n.position);n.angles.y+=angle-oldAngle;n.localScale*=ratio;}else if(!affected.Contains(n.sourceUid)){var t=ResolvePart(n);if(t){t.position=point(t.position);t.rotation=turn*t.rotation;t.localScale*=ratio;n.position=t.localPosition;n.angles=t.localEulerAngles;n.localScale=t.localScale;n.poseEdited=true;}}}else if(string.IsNullOrEmpty(n.placedUid)){n.position=point(n.position);n.angles.y+=angle-oldAngle;n.localScale*=ratio;}}
  node.position=position;node.angles.y=angle;node.localScale=Vector3.one*size;node.poseEdited=true;
  foreach(var p in objects)if(IsContainer(p.data.kind)){houseMatrices[p.data.uid]=p.go.transform.localToWorldMatrix;houseRotations[p.data.uid]=p.go.transform.rotation;}SyncMarinaBerth();SyncYachtItem();ApplyHierarchyPrimitives();RecordGraphTransforms();
 }
 void EditPrimitivePose(SceneNode node,Vector3 pos,Vector3 angles,Vector3 size){node.position=pos;node.angles=angles;node.localScale=new Vector3(Mathf.Max(.02f,size.x),Mathf.Max(.02f,size.y),Mathf.Max(.02f,size.z));node.poseEdited=true;ApplyHierarchyPrimitives();var p=FindItem(node.sourceUid);var t=ResolvePart(node);if(p!=null&&t==p.go.transform){p.data.position=t.position;p.data.rotation=t.eulerAngles.y;p.data.scale=t.localScale.x;}}
 void AddGraphSelectionRenderers(List<Renderer> renderers){if(room||hierarchyLegacy||preview||string.IsNullOrEmpty(hierarchySelection))return;renderers.Clear();foreach(var n in sceneHierarchy.nodes){if(!sceneHierarchy.Descendant(n.id,hierarchySelection))continue;var p=FindItem(n.placedUid);if(p!=null)renderers.AddRange(p.go.GetComponentsInChildren<Renderer>());else if(n.type==SceneNodeKind.Primitive){var t=n.primitive>=0&&primitiveObjects.TryGetValue(n.id,out var go)?go.transform:ResolvePart(n);if(t&&t.GetComponent<Renderer>())renderers.Add(t.GetComponent<Renderer>());}}}
 void DeleteGraphNode(SceneNode node){if(node==null||node.type==SceneNodeKind.Island||node.type==SceneNodeKind.Region&&sceneHierarchy.nodes.Count(n=>n.type==SceneNodeKind.Region)==1)return;Remember();if(node.type==SceneNodeKind.Primitive&&node.primitive<0){node.hidden=true;ApplyHierarchyPrimitives();hierarchySelection=null;return;}
  var ids=sceneHierarchy.nodes.Where(n=>sceneHierarchy.Descendant(n.id,node.id)).Select(n=>n.id).ToHashSet();var placed=sceneHierarchy.nodes.Where(n=>ids.Contains(n.id)&&!string.IsNullOrEmpty(n.placedUid)).Select(n=>n.placedUid).ToHashSet();if(room&&objects.Any(p=>p.go==room&&placed.Contains(p.data.uid)))ExitRoom();foreach(var p in objects.Where(p=>placed.Contains(p.data.uid)).ToArray()){if(p.data.kind==YachtKind){yacht=null;yachtSailing=false;}p.go.SetActive(false);Destroy(p.go);objects.Remove(p);}foreach(var id in ids)if(primitiveObjects.TryGetValue(id,out var go)){go.SetActive(false);Destroy(go);primitiveObjects.Remove(id);}sceneHierarchy.nodes.RemoveAll(n=>ids.Contains(n.id));sceneHierarchy.Invalidate();selected=null;hierarchyLegacy=false;hierarchySelection=null;hierarchyFocus=node.parent??"island";
 }
}
}
