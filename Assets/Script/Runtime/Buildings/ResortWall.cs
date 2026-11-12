using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public class ResortWall:MonoBehaviour {
 public const float FloorThickness=.1f;
 public int index;public float width,height=3.3f;public List<WindowOpening> openings=new List<WindowOpening>();
 Material wallMaterial,frameMaterial;
 bool exterior;
 GameObject footprint;
 public static ResortWall Create(Transform house,int index,Vector3 position,float yaw,float width,Material material,float wallHeight=3.3f,bool modular=false){
  var go=new GameObject(index==0?"Rear wall":"Side wall");go.transform.SetParent(house,false);go.transform.localPosition=position;go.transform.localRotation=Quaternion.Euler(0,yaw,0);
  var wall=go.AddComponent<ResortWall>();wall.index=index;wall.width=width;wall.height=wallHeight;wall.wallMaterial=material;var content=ResortContentLibrary.Current;wall.frameMaterial=content.buildingFrameMaterial?content.buildingFrameMaterial:content.primitiveMaterial;wall.exterior=modular;if(modular)go.name="Module wall";wall.CreateFootprint();wall.Rebuild();return wall;
 }
 void CreateFootprint(){
  // A sibling survives the wall's cutaway deactivation and follows the house transform.
  footprint=new GameObject("Hidden wall footprint");footprint.transform.SetParent(transform.parent,false);
  var p=transform.localPosition;p.y=transform.localPosition.y-height/2+.025f;footprint.transform.localPosition=p;footprint.transform.localRotation=transform.localRotation;
  footprint.AddComponent<SupportedWallFootprint>().Initialize(width);
  footprint.SetActive(false);
 }
 public void ShowFootprint(bool visible){if(footprint&&footprint.activeSelf!=visible)footprint.SetActive(visible);}
 void OnDestroy(){if(footprint){if(Application.isPlaying)Destroy(footprint);else DestroyImmediate(footprint);}}
 public Vector2 Center(WindowOpening opening){if(!opening.anchored)return new Vector2(opening.x,opening.y);var p=transform.InverseTransformPoint(transform.parent.TransformPoint(opening.anchor));return new Vector2(p.x,p.y);}
 Rect OpeningRect(WindowOpening o){var c=Center(o);return new Rect(c.x-o.width/2,c.y-o.height/2,o.width,o.height);}
 bool Belongs(WindowOpening o){if(o.wall!=index)return false;var b=OpeningRect(o);return b.xMin>=-width/2-.001f&&b.xMax<=width/2+.001f&&b.yMin>=-height/2-.001f&&b.yMax<=height/2+.001f;}
 bool IntersectsOpening(WindowOpening o)=>o.wall==index&&OpeningRect(o).Overlaps(new Rect(-width/2,-height/2,width,height));
 bool OwnsFrame(WindowOpening o){if(o.wall!=index)return false;var c=Center(o);return c.x>=-width/2-.001f&&c.x<width/2-.001f&&c.y>=-height/2-.001f&&c.y<height/2-.001f;}
 public bool HostsOpening(WindowOpening opening)=>OwnsFrame(opening);
 public bool Fit(float x,float y,float w,float h,out Vector2 center,WindowOpening ignore=null,bool door=false){
  const float margin=.16f;
  center=Vector2.zero;
  if(w<.5f||h<.5f||w>width-margin*2||h>height-margin*2)return false;
  center=new Vector2(Mathf.Clamp(x,-width/2+margin+w/2,width/2-margin-w/2),Mathf.Clamp(y,-height/2+margin+h/2,height/2-margin-h/2));
  if(door)center.y=-height/2+h/2;
  var candidate=new Rect(center.x-w/2-.12f,center.y-h/2-.12f,w+.24f,h+.24f);
  foreach(var opening in openings)if(opening.wall==index&&opening!=ignore&&candidate.Overlaps(OpeningRect(opening)))return false;
  return true;
 }
 // A single opening can cut several envelope segments sharing the same wall index.
 public void RebuildOpeningSegments(){
  if(!transform.parent){Rebuild();return;}
  foreach(var wall in transform.parent.GetComponentsInChildren<ResortWall>(true))
   if(wall.index==index&&ReferenceEquals(wall.openings,openings))wall.Rebuild();
 }
 public void Rebuild(){
  var oldChildren=new List<GameObject>();foreach(Transform c in transform)oldChildren.Add(c.gameObject);
  foreach(var child in oldChildren){child.SetActive(false);if(Application.isPlaying)Destroy(child);else DestroyImmediate(child);}
  var xs=new List<float>{-width/2,width/2};var ys=new List<float>{-height/2,height/2};
  foreach(var o in openings)if(IntersectsOpening(o)){var rect=OpeningRect(o);xs.Add(Mathf.Max(-width/2,rect.xMin));xs.Add(Mathf.Min(width/2,rect.xMax));ys.Add(Mathf.Max(-height/2,rect.yMin));ys.Add(Mathf.Min(height/2,rect.yMax));}
  xs.Sort();ys.Sort();
  for(int x=0;x<xs.Count-1;x++)for(int y=0;y<ys.Count-1;y++){
   float w=xs[x+1]-xs[x],h=ys[y+1]-ys[y];if(w<.001f||h<.001f)continue;
   var center=new Vector2((xs[x]+xs[x+1])/2,(ys[y]+ys[y+1])/2);bool hole=false;
   foreach(var o in openings)if(IntersectsOpening(o)&&OpeningRect(o).Contains(center)){hole=true;break;}
   // Adjacent wall sections must meet at their shared height, even without a slab.
   float panelTop=ys[y+1];
   float panelBottom=ys[y];
   if(!hole&&panelTop-panelBottom>.001f){var panel=ResortGeometry.Part(transform,"Wall panel",new Vector3(center.x,(panelBottom+panelTop)/2,0),new Vector3(w,panelTop-panelBottom,.18f),wallMaterial);var solid=panel.GetComponent<CuttableSolid>()??panel.AddComponent<CuttableSolid>();solid.axis=CutAxis.Z;}
  }
  foreach(var o in openings)if(OwnsFrame(o)){var frame=Frame(o.width,o.height,frameMaterial,true,o.panoramic,o.door,exterior,o.glassDoor,o.slidingDoor);frame.transform.SetParent(transform,false);frame.transform.localPosition=new Vector3(Center(o).x,Center(o).y,0);var handle=frame.AddComponent<WindowHandle>();handle.wall=this;handle.opening=o;}
 }
 public static GameObject Frame(float width,float height,Material mat,bool colliders,bool panoramic=false,bool door=false,bool exterior=false,bool glassDoor=false,bool slidingDoor=false){
  var root=new GameObject(door?global::Seaside.LocalizedText.Get("b22dc052b9beb6d1"):global::Seaside.LocalizedText.Get("163c0da6504dea03"));float b=.085f;
  ResortGeometry.Part(root.transform,"Left jamb",new Vector3(-width/2,0,0),new Vector3(b,height+b,.28f),mat);
  ResortGeometry.Part(root.transform,"Right jamb",new Vector3(width/2,0,0),new Vector3(b,height+b,.28f),mat);
  ResortGeometry.Part(root.transform,"Lintel",new Vector3(0,height/2,0),new Vector3(width,b,.28f),mat);
  if(!door)ResortGeometry.Part(root.transform,"Sill",new Vector3(0,-height/2,0),new Vector3(width+.14f,b,.42f),mat);
  if(panoramic){int panels=Mathf.Max(2,Mathf.CeilToInt(width/1.1f));for(int i=1;i<panels;i++)ResortGeometry.Part(root.transform,"Window mullion",new Vector3(-width/2+width*i/panels,0,0),new Vector3(.055f,height,.12f),mat);}
  if(slidingDoor)root.AddComponent<ResortAutoDoor>().InitializeSliding(width,height,mat,colliders,exterior);
  else if(door)root.AddComponent<ResortAutoDoor>().Initialize(width,height,mat,glassDoor&&colliders);
  else if(colliders){
   var glass=ResortContentLibrary.Current.windowGlassMaterial;
   var pane=ResortGeometry.Part(root.transform,"Window glass",Vector3.zero,new Vector3(width,height,.035f),glass);
   var renderer=pane.GetComponent<Renderer>();
   renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   if(exterior){
    var properties=new MaterialPropertyBlock();
    properties.SetFloat("_ExteriorCoating",1f);
    renderer.SetPropertyBlock(properties);
   }
  }
  if(!colliders)foreach(var c in root.GetComponentsInChildren<Collider>()){c.enabled=false;Destroy(c);}
  return root;
 }
}
}


