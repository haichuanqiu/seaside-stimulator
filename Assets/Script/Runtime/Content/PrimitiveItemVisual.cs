using System;
using UnityEngine;
namespace Seaside {
public sealed class PrimitiveItemVisual:MonoBehaviour {
 Material owned;
 public static GameObject Create(ResortEditor.Item item){
  if(!Enum.TryParse(item.primitiveType,out PrimitiveType type)||!ColorUtility.TryParseHtmlString(item.primitiveColor,out var color))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("22e242bf8502f101"));
  var root=new GameObject(string.IsNullOrEmpty(item.primitiveName)?item.primitiveType:item.primitiveName);var part=GameObject.CreatePrimitive(type);part.transform.SetParent(root.transform,false);part.transform.localEulerAngles=item.primitiveAngles;part.transform.localScale=item.primitiveScale;
  var component=root.AddComponent<PrimitiveItemVisual>();component.owned=new Material(ResortContentLibrary.Current.primitiveMaterial);component.owned.color=color;part.GetComponent<Renderer>().sharedMaterial=component.owned;return root;
 }
 void OnDestroy(){if(owned)Destroy(owned);}
}
}
