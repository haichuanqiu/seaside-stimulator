using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public static class ResortStairOpening {
 public static void Add(Transform parent,Vector3 center,float halfWidth,float minZ,float maxZ,float depth){
  var go=new GameObject("楼梯井 · 纵向负空间");go.transform.SetParent(parent,false);go.transform.localPosition=center;var source=go.AddComponent<NegativeSpaceSource>();source.axis=CutAxis.Y;source.contactDepth=depth;source.contours.Add(new CutContour{points=new List<Vector2>{new Vector2(-halfWidth,minZ),new Vector2(halfWidth,minZ),new Vector2(halfWidth,maxZ),new Vector2(-halfWidth,maxZ)}});
 }
}
}
