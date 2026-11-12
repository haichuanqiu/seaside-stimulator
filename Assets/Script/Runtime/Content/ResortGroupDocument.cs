using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Seaside {
public partial class ResortEditor {
 public static bool HasGroupContent(Layout document)=>document?.root!=null&&(document.root.items.Count>0||document.root.groups.Count>0);
 public static List<Item> DocumentItems(Layout document){ReadGroupDocument(document);return document.items;}
 static string RoleFor(SceneNode node){
  if(node==null)return "normal";
  if(node.houseScope=="exterior")return "exterior";
  if(node.houseScope=="storey")return node.houseStorey==RoofStoreyId?"roof":"storey";
  return node.type==SceneNodeKind.Region?"region":"normal";
 }

 static BuildingData ReadBuilding(Item item){
  if(!IsBuilding(item))return null;
  return item.Building;
 }

 static void ApplyBuilding(Item item,BuildingData value){
  if(item==null||value==null)return;
  value.Normalize();item.Building=value;
 }

 Layout CreateGroupDocument(){
  ReconcileSceneHierarchy();
  var document=new Layout{version=1,root=new Group{id="root",name=global::Seaside.LocalizedText.Get("e25c462c67f6bc1c"),role="root"},hierarchy=sceneHierarchy,items=objects.Select(placed=>placed.data).ToList(),hotbar=new List<int>(walkHotbar),hotbarSlot=walkSlot};
  CommitDocumentProjection(document);
  return document;
 }

 static Item CopyItem(Item item)=>JsonUtility.FromJson<Item>(JsonUtility.ToJson(item));

 static Group FindDocumentGroup(Group group,string id){if(group==null)return null;if(group.id==id)return group;foreach(var child in group.groups){var found=FindDocumentGroup(child,id);if(found!=null)return found;}return null;}

 static void CommitDocumentProjection(Layout document){
  if(document?.hierarchy==null||document.items==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("021338f7780247f5"));
  document.hierarchy.Validate();if(document.hierarchy.Find("island")?.type!=SceneNodeKind.Island)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("2c72bf420c8420ac"));var byId=document.items.ToDictionary(item=>item.uid);var consumed=new HashSet<string>();var root=new Group{id="root",name=document.root?.name??global::Seaside.LocalizedText.Get("e25c462c67f6bc1c"),role="root"};
  Action<SceneNode,Group> append=null;append=(node,parent)=>{
   byId.TryGetValue(node.placedUid??"",out var item);
   if(node.type==SceneNodeKind.Item&&(item==null||!IsContainer(item))){if(item!=null&&consumed.Add(item.uid))parent.items.Add(CopyItem(item));return;}
   var group=new Group{id=item?.uid??node.id,name=node.name,role=RoleFor(node),storey=node.houseStorey,position=node.position,angles=node.angles,scale=node.localScale};
   if(item!=null){consumed.Add(item.uid);group.isBuilding=IsBuilding(item);group.typeId=item.kind;group.position=item.position;group.angles=new Vector3(0,item.rotation,0);group.scale=ItemScale(item);group.presentation=CopyItem(item);group.building=ReadBuilding(item);}
   parent.groups.Add(group);foreach(var child in document.hierarchy.Children(node.id))append(child,group);
  };
  foreach(var node in document.hierarchy.Children("island"))append(node,root);
  foreach(var item in document.items)if(!consumed.Contains(item.uid))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("908367ff3b532fcd")+item.uid);
  document.root=root;
 }

 public static void ReadGroupDocument(Layout document){
  if(document==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("20ccc26431f058bc"));
  document.items.Clear();document.hierarchy=new SceneHierarchy();
  var island=new SceneNode{id="island",name=document.root?.name??global::Seaside.LocalizedText.Get("e25c462c67f6bc1c"),type=SceneNodeKind.Island};document.hierarchy.nodes.Add(island);
  if(document.root==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("e999514cdc64cebc"));
  foreach(var group in document.root.groups)ReadGroup(group,"island",null,0,document);
  if(document.root.items.Count>0){var loose=new Group{id="default",name=global::Seaside.LocalizedText.Get("cb73c5808db80c35"),role="region",items=document.root.items};ReadGroup(loose,"island",null,0,document);}
  document.hierarchy.Invalidate();document.hierarchy.Validate();
 }

 static void ReadGroup(Group group,string parent,string owner,int inheritedStorey,Layout document){
  if(group==null||string.IsNullOrEmpty(group.id))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("abd7179a00aa3561"));
  bool building=group.isBuilding;string nodeId=group.role=="exterior"&&owner!=null?"house-scope:"+owner+":exterior":(group.role=="storey"||group.role=="roof")&&owner!=null?"house-scope:"+owner+":"+group.storey:"group:"+group.id;var node=new SceneNode{id=nodeId,parent=parent,name=group.name,type=group.role=="region"?SceneNodeKind.Region:SceneNodeKind.Layer,interaction=building?"building":group.typeId==MarinaKind?"marina":null,houseOwner=group.role=="exterior"||group.role=="storey"||group.role=="roof"?owner:null,houseScope=group.role=="exterior"?"exterior":group.role=="storey"||group.role=="roof"?"storey":null,houseStorey=group.storey,position=group.position,angles=group.angles,localScale=group.scale};
  string nextOwner=owner;int nextStorey=group.role=="storey"||group.role=="roof"?group.storey:inheritedStorey;
  if(group.typeId>=0||building){var item=group.presentation==null?new Item():CopyItem(group.presentation);item.buildingGroup=building;item.uid=group.id;item.kind=group.typeId>=0?group.typeId:0;if(group.typeId<0)item.generatedHouse=true;item.position=group.position;item.rotation=group.angles.y;item.scale=Mathf.Max(.0001f,group.scale.x);item.planarScale=new Vector2(group.scale.x/Mathf.Max(.0001f,group.scale.x),group.scale.z/Mathf.Max(.0001f,group.scale.x));item.heightScale=group.scale.y/item.scale;var data=group.building==null?null:JsonUtility.FromJson<BuildingData>(JsonUtility.ToJson(group.building));ApplyBuilding(item,data);document.items.Add(item);node.placedUid=item.uid;nextOwner=item.uid;}
  document.hierarchy.nodes.Add(node);
  foreach(var child in group.groups)ReadGroup(child,nodeId,nextOwner,nextStorey,document);
  foreach(var item in group.items)ReadItem(item,nodeId,nextOwner,nextStorey,document);
 }

 static void ReadItem(Item item,string parent,string owner,int storey,Layout document){
  if(item==null)return;item=CopyItem(item);if(item.kind==2||item.kind==4)ItemCurveController.RestoreBeforeCreate(item);if(string.IsNullOrEmpty(item.uid))item.uid=Guid.NewGuid().ToString("N");item.owner=owner;item.storey=storey;document.items.Add(item);
  string name=item.generator=="seaPlatform"?global::Seaside.LocalizedText.Get("8861e05218be7e6b"):item.generator=="primitive"&&!string.IsNullOrEmpty(item.primitiveName)?item.primitiveName:ResortContentLibrary.Current.Get(item.kind).name;
  var definition=ResortContentLibrary.Current.Get(ResortContentLibrary.Current.PresetFor(item));
  document.hierarchy.nodes.Add(new SceneNode{id="placed:"+item.uid,parent=parent,name=name,type=SceneNodeKind.Item,placedUid=item.uid,sourceUid=item.uid,interaction=definition.hierarchyInteraction,houseExterior=GraphRole(document.hierarchy,parent)=="exterior"});
 }

 static string GraphRole(SceneHierarchy hierarchy,string nodeId){var node=hierarchy.Find(nodeId);return node?.houseScope??"normal";}
}
}
