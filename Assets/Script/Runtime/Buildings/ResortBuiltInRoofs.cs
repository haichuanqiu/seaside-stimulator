using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void RegisterHouseRoofs(Placed house){
  var circular=new List<GameObject>();foreach(Transform t in house.go.transform)if(t.name=="Roof")circular.Add(t.gameObject);
  var shaped=new List<RoofGeometrySpec>(house.go.GetComponentsInChildren<RoofGeometrySpec>(true));int index=objects.IndexOf(house);
  if(!house.data.roofsDetached&&circular.Count>0){
   var root=ResortGeometry.Create(27);var position=house.go.transform.TransformPoint(new Vector3(0,3.56f,0));root.transform.SetPositionAndRotation(position,house.go.transform.rotation);root.transform.localScale=house.go.transform.lossyScale;
   var item=new Placed{go=root,data=new Item{uid=Guid.NewGuid().ToString("N"),owner=house.data.uid,storey=RoofStoreyId,kind=27,position=position,rotation=root.transform.eulerAngles.y,scale=root.transform.lossyScale.x}};objects.Insert(index++,item);InitializeItemStorey(item);
  }
  foreach(var part in circular){part.SetActive(false);Destroy(part);}
  foreach(var spec in shaped){
   if(house.data.roofsDetached){spec.gameObject.SetActive(false);Destroy(spec.gameObject);continue;}
   var root=spec.gameObject;var position=root.transform.position;float rotation=root.transform.eulerAngles.y,scale=root.transform.lossyScale.x;root.transform.SetParent(null,true);root.name="预设茅草屋顶";
   var item=new Placed{go=root,data=new Item{uid=Guid.NewGuid().ToString("N"),owner=house.data.uid,storey=RoofStoreyId,kind=18,position=position,rotation=rotation,scale=scale,roofShape=spec.shape,roofCorners=spec.corners,roofLayered=spec.layered}};objects.Insert(index++,item);InitializeItemStorey(item);
  }
  house.data.roofsDetached=true;
 }
}
}
