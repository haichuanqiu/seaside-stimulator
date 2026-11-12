using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 bool restoringLayout;
 bool CanPlaceHouseAtEndpoint=>!walkMode&&!preview&&selected!=null&&selected.data.kind==4&&selected.data.bezierKeys!=null&&selected.data.bezierKeys.Count>=2&&bezierHandle==0&&(bezierKey==0||bezierKey==selected.data.bezierKeys.Count-1);
 static bool IsHousePreset(int id)=>ItemSystem.Preset(id).presetKind==ResortPresetKind.Building;
 void PlaceHouseAtEndpoint(int kind){
  if(!CanPlaceHouseAtEndpoint||!IsHousePreset(kind))return;
  ReconcileSceneHierarchy();var path=selected;string sceneParent=ConnectionPlacementParent(PlacedNode(path.data.uid));var key=path.data.bezierKeys[bezierKey];bool first=bezierKey==0;
  Vector3 direction=path.go.transform.TransformDirection(first?-key.outTangent:-key.inTangent);direction.y=0;
  if(direction.sqrMagnitude<.00001f){int neighbor=first?1:path.data.bezierKeys.Count-2;direction=path.go.transform.TransformVector(key.position-path.data.bezierKeys[neighbor].position);direction.y=0;}
  if(direction.sqrMagnitude<.00001f)direction=Vector3.forward;
  var endpoint=path.go.transform.TransformPoint(key.position+Vector3.up*.27f);float rotation=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
  Remember();Add(kind,endpoint,rotation,1);pendingCompositeRoot=null;var house=objects[objects.Count-1];Placed entrance=null;
  foreach(var p in objects)if(p.data.kind==31&&p.data.owner==house.data.uid){entrance=p;break;}
  if(entrance!=null){
   // The accessory's forward axis points inward from its outer anchor into the house.
   // Align that axis with the curve's outward endpoint tangent, including side/rear entrances.
   Vector3 entryDirection=entrance.go.transform.forward;entryDirection.y=0;
   float turn=Vector3.SignedAngle(entryDirection,direction,Vector3.up);
   house.data.rotation=Mathf.Repeat(house.data.rotation+turn,360);
   house.go.transform.rotation=Quaternion.Euler(0,house.data.rotation,0);SyncOwnedTransforms();
   house.data.position+=endpoint-EntranceAnchor(entrance);
   house.go.transform.position=house.data.position;SyncOwnedTransforms();
  }
  ReconcileSceneHierarchy();var houseNode=PlacedNode(house.data.uid);if(houseNode!=null&&sceneHierarchy.CanMove(houseNode.id,sceneParent)){sceneHierarchy.Move(houseNode.id,sceneParent);houseNode.poseEdited=true;BindHierarchyOwners();}NavigateToPlacedItem(house);browseCatalog=true;category=(int)CatalogSection.Presets;message=global::Seaside.LocalizedText.Get("8c8de1caf36bb104");
 }
}
}
