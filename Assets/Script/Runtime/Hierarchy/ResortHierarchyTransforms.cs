using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 readonly Dictionary<string,Matrix4x4> graphNativeMatrices=new Dictionary<string,Matrix4x4>();
 readonly Dictionary<string,Vector3> graphPositions=new Dictionary<string,Vector3>();
 void RecordGraphTransforms(){graphNativeMatrices.Clear();foreach(var p in objects)if(p.go)graphNativeMatrices[p.data.uid]=p.go.transform.localToWorldMatrix;graphPositions.Clear();if(sceneHierarchy!=null)foreach(var n in sceneHierarchy.nodes)graphPositions[n.id]=n.position;}
 int GraphDepth(SceneNode n){int depth=0;for(var p=GraphNode(n?.parent);p!=null&&depth<sceneHierarchy.nodes.Count;p=GraphNode(p.parent))depth++;return depth;}
 void SyncGraphTransforms(){
  if(sceneHierarchy==null||sceneHierarchy.nodes.Count==0)return;
  var changed=objects.Where(p=>p.go&&graphNativeMatrices.TryGetValue(p.data.uid,out var before)&&p.go.transform.localToWorldMatrix!=before).OrderBy(p=>GraphDepth(PlacedNode(p.data.uid))).ToArray();
  if(changed.Length==0){RecordGraphTransforms();return;}
  var propagated=new HashSet<string>();
  foreach(var parent in changed){var root=PlacedNode(parent.data.uid);if(root==null)continue;var matrix=parent.go.transform.localToWorldMatrix;var delta=matrix*graphNativeMatrices[parent.data.uid].inverse;float ratio=delta.GetColumn(0).magnitude;float angle=delta.rotation.eulerAngles.y;
   var boat=parent.data.kind==MarinaKind?sceneHierarchy.nodes.FirstOrDefault(n=>!string.IsNullOrEmpty(n.placedUid)&&FindItem(n.placedUid)?.data.kind==YachtKind):null;
   foreach(var n in sceneHierarchy.nodes){if(n.id==root.id||!sceneHierarchy.Descendant(n.id,root.id)||boat!=null&&sceneHierarchy.Descendant(n.id,boat.id))continue;
    var p=FindItem(n.placedUid);if(p!=null){if(!graphNativeMatrices.TryGetValue(p.data.uid,out var before)||p.go.transform.localToWorldMatrix!=before)continue;p.data.position=delta.MultiplyPoint3x4(p.go.transform.position);p.data.rotation+=Mathf.DeltaAngle(0,angle);p.data.scale*=ratio;p.go.transform.SetPositionAndRotation(p.data.position,Quaternion.Euler(0,p.data.rotation,0));p.go.transform.localScale=ItemScale(p.data);}
    else if((n.type!=SceneNodeKind.Primitive||n.primitive>=0)&&!propagated.Contains(n.id)&&graphPositions.TryGetValue(n.id,out var previous)&&n.position==previous){n.position=delta.MultiplyPoint3x4(n.position);n.angles.y+=Mathf.DeltaAngle(0,angle);n.localScale*=ratio;propagated.Add(n.id);}
   }
  }
  foreach(var p in objects)if(p.go&&IsContainer(p.data.kind)){houseMatrices[p.data.uid]=p.go.transform.localToWorldMatrix;houseRotations[p.data.uid]=p.go.transform.rotation;}
  RecordGraphTransforms();
 }
}
}
