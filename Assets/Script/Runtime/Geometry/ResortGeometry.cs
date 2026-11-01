using UnityEngine;
namespace Seaside {
public static partial class ResortGeometry {
 public static Material Mat(string hex,float smooth=.25f){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));ColorUtility.TryParseHtmlString(hex,out var c);m.color=c;m.SetFloat("_Smoothness",smooth);return m;}
 public static GameObject Part(Transform p,string name,Vector3 pos,Vector3 scale,Material mat,PrimitiveType type=PrimitiveType.Cube){var o=GameObject.CreatePrimitive(type);o.name=name;o.transform.SetParent(p,false);o.transform.localPosition=pos;o.transform.localScale=scale;o.GetComponent<Renderer>().sharedMaterial=mat;if(type==PrimitiveType.Cube)CuttableSolid.Register(o,name);if(type==PrimitiveType.Sphere){var sphere=o.GetComponent<Collider>();if(sphere){sphere.enabled=false;Object.Destroy(sphere);}if(name!="Lagoon")o.AddComponent<MeshCollider>().sharedMesh=o.GetComponent<MeshFilter>().sharedMesh;}return o;}
 public static GameObject Create(int id)=>ResortContentLibrary.Current.CreateVisual(id);
 public static string[] Names=>ResortItemCatalog.Names;
}
}
