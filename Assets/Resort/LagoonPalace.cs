using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
// A composed, editable room preset. All dimensions below are house-local metres.
public static class LagoonPalace {
 public const string Key="lagoon-palace";
 public static ResortEditor.Item Definition(){
  var d=new ResortEditor.Item{kind=0,preset=Key,baseStorey=1};d.storeys.Add(new Storey{id=1,height=.26f});d.storeys.Add(new Storey{id=2,height=3.66f});
  d.blocks.Add(new RoomBlock{storey=1,origin=new Vector3(0,.26f,2),size=new Vector3(12,3.4f,8)});
  d.blocks.Add(new RoomBlock{storey=2,origin=new Vector3(0,3.66f,2.7f),size=new Vector3(10,3.1f,6.6f)});
  for(int s=-1;s<=1;s+=2){d.blocks.Add(new RoomBlock{storey=1,origin=new Vector3(s*8.5f,.26f,0),size=new Vector3(6,3.4f,9)});d.blocks.Add(new RoomBlock{storey=1,origin=new Vector3(s*11,.26f,-3.2f),size=new Vector3(5,3.4f,5.4f)});}
  // Real apertures: wide sliding doors face the terrace; upper openings face the sea.
  Window(d,2,-1,-2,new Vector3(0,1.8f,-2),9.6f,2.75f);
  Window(d,2,-1,-.6f,new Vector3(0,5.12f,-.6f),8.5f,2.5f);
  for(int s=-1;s<=1;s+=2){Window(d,2,-1,-5.9f,new Vector3(s*11,1.85f,-5.9f),3.8f,2.65f);Window(d,0,s,s*13.5f,new Vector3(s*13.5f,1.9f,-2.5f),3.8f,1.8f);}
  return d;
 }
 static void Window(ResortEditor.Item d,int axis,int sign,float plane,Vector3 anchor,float width,float height){d.windows.Add(new WindowOpening{anchored=true,wall=ResortBuilding.PlaneIndex(axis,sign,plane),anchor=anchor,width=width,height=height});}
 static Material timber,plaster,thatch,trim,turquoise,cushion;
 static void Materials(){if(timber)return;timber=ResortGeometry.Mat("#A67B50");plaster=ResortGeometry.Mat("#F7EDD4");trim=ResortGeometry.Mat("#6A4B34");turquoise=ResortGeometry.Mat("#159F9B",.85f);cushion=ResortGeometry.Mat("#EDE7D5");thatch=ResortGeometry.Mat("#B79A70");thatch.SetFloat("_Cull",0);thatch.doubleSidedGI=true;
  var tex=new Texture2D(256,256){name="Original woven palm thatch",wrapMode=TextureWrapMode.Repeat};var pixels=new Color[256*256];for(int y=0;y<256;y++)for(int x=0;x<256;x++){float noise=Mathf.PerlinNoise(x*.53f,y*.08f)*.22f+Mathf.PerlinNoise(x*.1f,y*.4f)*.12f;float line=(y%32<2?-.12f:0)+Mathf.Sin(x*2.17f+y*.04f)*.035f;pixels[y*256+x]=new Color(.78f+noise+line,.7f+noise+line,.55f+noise+line);}tex.SetPixels(pixels);tex.Apply();thatch.mainTexture=tex;thatch.mainTextureScale=new Vector2(3,2);
 }
 static GameObject P(Transform t,string n,Vector3 p,Vector3 size,Material m)=>ResortGeometry.Part(t,n,p,size,m);
 static void Child(Transform parent,int kind,Vector3 p,float angle=0,float scale=1){var go=ResortGeometry.Create(kind);go.transform.SetParent(parent,false);go.transform.localPosition=p;go.transform.localRotation=Quaternion.Euler(0,angle,0);go.transform.localScale=Vector3.one*scale;}
 public static GameObject CreateRoof(Vector3 shape,int corners,bool layered){Materials();var root=new GameObject("预设茅草屋顶");Hip(root.transform,Vector3.zero,shape.x,shape.z,shape.y,corners,!layered);return root;}
 public static GameObject CreatePart(int kind){
  Materials();var go=new GameObject(ResortGeometry.Names[kind]);var t=go.transform;
  switch(kind){
   case 18:Hip(t,Vector3.zero,10,7,2.2f,8,true);break;
   case 19:
    for(int i=0;i<14;i++)P(t,"Stair tread",new Vector3(0,.12f+i*.24f,i*.32f),new Vector3(1.6f,.24f,.36f),timber);
    for(int side=-1;side<=1;side+=2){var beam=P(t,"Stair stringer",new Vector3(side*.72f,1.57f,2.08f),new Vector3(.13f,.2f,5.25f),trim);beam.transform.localRotation=Quaternion.Euler(-36.87f,0,0);for(int i=0;i<14;i++)P(t,"Stair railing post",new Vector3(side*.76f,.72f+i*.24f,i*.32f),new Vector3(.06f,1.2f,.06f),trim);var rail=P(t,"Stair handrail",new Vector3(side*.76f,2.28f,2.08f),new Vector3(.1f,.1f,5.25f),trim);rail.transform.localRotation=Quaternion.Euler(-36.87f,0,0);}break;
   case 21:Rail(t,new Vector3(-2,0,0),new Vector3(2,0,0));break;
   case 22:
    Arc(t,"Pool basin",Vector3.zero,5.5f,3,3.5f,1.3f,0,180,.45f,plaster);
    Arc(t,"Pool water",Vector3.up*.06f,5.25f,2.75f,3.75f,1.55f,0,180,.03f,turquoise);
    Arc(t,"Pool outer coping",Vector3.up*.13f,5.6f,3.1f,5.2f,2.7f,0,180,.12f,plaster);
    Arc(t,"Pool inner coping",Vector3.up*.13f,3.8f,1.6f,3.45f,1.25f,0,180,.12f,plaster);break;
   case 23:
    Arc(t,"Circular lounge deck",Vector3.zero,4,2.8f,0,0,0,360,.25f,timber);
    Arc(t,"Circular sofa",Vector3.up*.3f,3.45f,2.3f,2.7f,1.65f,0,330,.4f,cushion);
    ResortGeometry.Part(t,"Round table",Vector3.up*.45f,new Vector3(1.1f,.16f,1.1f),plaster,PrimitiveType.Cylinder);break;
   case 24:
    ResortGeometry.Part(t,"Gazebo deck",Vector3.zero,new Vector3(2.4f,.12f,2.4f),timber,PrimitiveType.Cylinder);
    for(int i=0;i<6;i++){float a=i*Mathf.PI/3;P(t,"Gazebo post",new Vector3(Mathf.Cos(a)*1.8f,1.5f,Mathf.Sin(a)*1.8f),new Vector3(.12f,3,.12f),trim);}Hip(t,Vector3.up*3,4.8f,4.8f,1.1f,6,true);break;
   case 25:
    ResortGeometry.Part(t,"Round tabletop",Vector3.up*.8f,new Vector3(1.2f,.08f,1.2f),plaster,PrimitiveType.Cylinder);
    ResortGeometry.Part(t,"Table pedestal",Vector3.up*.38f,new Vector3(.2f,.38f,.2f),timber,PrimitiveType.Cylinder);break;
   case 26:Arc(t,"Curved timber terrace",Vector3.zero,6,4,3.7f,2,0,180,.22f,timber);break;
  }
  if(kind==19)ResortStairOpening.Add(t,Vector3.up*3.35f,1.05f,.4f,4.65f,.8f);
  return go;
 }
 public static GameObject Create(){
  Materials();var root=new GameObject("双翼海景行宫");var data=Definition();root.AddComponent<ResortBuilding>().Initialize(data.blocks,data.windows);
  var details=new GameObject("Palace details");details.transform.SetParent(root.transform,false);var t=details.transform;
  // Raised timber terrace, split around the curved pool instead of covering it.
  P(t,"Deck",new Vector3(0,.1f,3),new Vector3(29,.2f,10),timber);
  P(t,"Deck",new Vector3(0,.1f,-3.25f),new Vector3(14,.2f,2.5f),timber);
  Arc(t,"Poolside inner terrace",new Vector3(0,.2f,-4.5f),4.85f,1.75f,0,0,0,180,.2f,timber);
  P(t,"Deck",new Vector3(0,.08f,-6.65f),new Vector3(3,.24f,1.5f),timber);
  for(int side=-1;side<=1;side+=2)P(t,"Deck",new Vector3(side*10.7f,.1f,-6.4f),new Vector3(7.4f,.2f,8.8f),timber);
  for(int i=0;i<50;i++){float x=-14.4f+i*.58f;P(t,"Deck seam",new Vector3(x,.205f,3),new Vector3(.018f,.008f,10),trim);}
  for(int side=-1;side<=1;side+=2)for(int i=0;i<13;i++)P(t,"Deck seam",new Vector3(side*10.7f,.205f,-10.55f+i*.66f),new Vector3(7.4f,.008f,.016f),trim);
  for(int x=-14;x<=14;x+=4)for(int z=-10;z<=6;z+=4)if(Mathf.Abs(x)>7||z>=-2)P(t,"White water piling",new Vector3(x,-1.6f,z),new Vector3(.23f,3.6f,.23f),plaster);
  // A crescent pool opens toward a round sunken lounge at the front.
  Arc(t,"Pool basin",new Vector3(0,-.05f,-4.5f),7.5f,3.5f,4.9f,1.8f,0,180,.5f,plaster);
  Arc(t,"Pool water",new Vector3(0,.3f,-4.5f),7.22f,3.25f,5.12f,2.03f,0,180,.035f,turquoise);
  Arc(t,"Pool outer coping",new Vector3(0,.36f,-4.5f),7.6f,3.6f,7.2f,3.2f,0,180,.13f,plaster);
  Arc(t,"Pool inner coping",new Vector3(0,.36f,-4.5f),5.2f,2.1f,4.85f,1.75f,0,180,.13f,plaster);
  Arc(t,"Curved boardwalk",new Vector3(0,.12f,-4.5f),8.3f,4.3f,7.6f,3.6f,0,180,.2f,timber);
  Arc(t,"Round lounge deck",new Vector3(0,-.1f,-9.5f),4,2.8f,0,0,0,360,.25f,timber);
  Arc(t,"Sunken circular sofa",new Vector3(0,.18f,-9.5f),3.45f,2.3f,2.7f,1.65f,0,330,.4f,cushion);
  var table=ResortGeometry.Part(t,"Round dining table",new Vector3(0,.35f,-9.5f),new Vector3(1.1f,.16f,1.1f),plaster,PrimitiveType.Cylinder);
  for(int s=-1;s<=1;s+=2)P(t,"Table decor",new Vector3(s*.35f,.56f,-9.5f),new Vector3(.35f,.08f,.35f),ResortGeometry.Mat("#D98654"));
  // Upper balcony and a proper second-floor plate.
  var upper=new GameObject("Upper storey furnishings");upper.transform.SetParent(t,false);var u=upper.transform;
  P(u,"Module floor",new Vector3(0,3.58f,2.7f),new Vector3(10,.16f,6.6f),timber);
  P(u,"Module floor",new Vector3(0,3.56f,-1.5f),new Vector3(11.5f,.2f,2.2f),timber);Rail(u,new Vector3(-5.7f,3.66f,-2.55f),new Vector3(5.7f,3.66f,-2.55f));
  Rail(u,new Vector3(-5.7f,3.66f,-2.55f),new Vector3(-5.7f,3.66f,-.5f));Rail(u,new Vector3(5.7f,3.66f,-2.55f),new Vector3(5.7f,3.66f,-.5f));
  Child(u,6,new Vector3(0,3.66f,3.5f),180);Child(u,7,new Vector3(0,3.66f,1.5f),0,.7f);
  for(int level=0;level<2;level++){var parent=level==0?t:u;float y=level==0?.26f:3.66f,z=level==0?-2:-.6f;for(int i=-4;i<=4;i++)P(parent,"Sliding door mullion",new Vector3(i,y+1.4f,z),new Vector3(.07f,2.8f,.11f),plaster);P(parent,"Door lintel",new Vector3(0,y+2.82f,z),new Vector3(9.3f,.1f,.14f),trim);}
  for(int i=0;i<14;i++)P(t,"Interior staircase",new Vector3(-4.6f,.26f+i*.243f,4.8f-i*.32f),new Vector3(1.25f,.18f,.4f),timber);
  ResortStairOpening.Add(t,new Vector3(-4.6f,3.66f,0),.85f,.2f,4.25f,.4f);
  // Lower living room, bedrooms and lounge terrace.
  Child(t,6,new Vector3(-2.7f,.26f,3),90);Child(t,6,new Vector3(2.7f,.26f,3),-90);Child(t,7,new Vector3(0,.26f,2));
  for(int s=-1;s<=1;s+=2){Child(t,5,new Vector3(s*8.5f,.26f,1),180);Child(t,11,new Vector3(s*5.2f,.26f,-1));for(int i=0;i<3;i++)Child(t,8,new Vector3(s*(9+i*1.4f),.24f,-7.5f),s*12);Child(t,10,new Vector3(s*11,.24f,-7),0,1.3f);}
  // Curved pergola / daybed pavilion on the right terrace.
  for(int i=0;i<6;i++){float a=i*Mathf.PI/3;P(t,"Gazebo post",new Vector3(10.7f+Mathf.Cos(a)*1.8f,1.6f,-4.8f+Mathf.Sin(a)*1.8f),new Vector3(.11f,2.8f,.11f),trim);}
  Hip(t,new Vector3(10.7f,3,-4.8f),4.5f,4.5f,1,6);
  for(int i=0;i<7;i++)P(t,"Terrace stair",new Vector3(13.3f,-i*.16f,-7.5f-i*.45f),new Vector3(2.2f,.18f,.6f),timber);
  Rail(t,new Vector3(-14.25f,.22f,-10.5f),new Vector3(-14.25f,.22f,-3));Rail(t,new Vector3(-14.25f,.22f,-10.5f),new Vector3(-4,.22f,-10.5f));Rail(t,new Vector3(4,.22f,-10.5f),new Vector3(12,.22f,-10.5f));
  // Hipped thatch roofs form the silhouette of the reference's central crown and wings.
  Hip(t,new Vector3(0,6.82f,2.7f),13,9,2.15f);
  for(int side=-1;side<=1;side+=2){Hip(t,new Vector3(side*8.5f,3.74f,0),7.5f,10.5f,1.7f);Hip(t,new Vector3(side*11,3.74f,-3.2f),6.5f,7,1.4f);}
  details.AddComponent<PalaceDetails>();return root;
 }
 static void Rail(Transform t,Vector3 a,Vector3 b){float length=Vector3.Distance(a,b);int n=Mathf.CeilToInt(length/.5f);for(int i=0;i<=n;i++)P(t,"Balustrade spindle",Vector3.Lerp(a,b,i/(float)n)+Vector3.up*.48f,new Vector3(.055f,.96f,.055f),trim);var bar=P(t,"Timber handrail",(a+b)/2+Vector3.up, new Vector3(length,.1f,.13f),trim);bar.transform.localRotation=Quaternion.FromToRotation(Vector3.right,b-a);}
 static void Hip(Transform t,Vector3 center,float width,float depth,float height,int corners=8,bool solid=false){
  var go=new GameObject("Palace thatch roof");go.transform.SetParent(t,false);go.transform.localPosition=center;var spec=go.AddComponent<RoofGeometrySpec>();spec.shape=new Vector3(width,height,depth);spec.corners=corners;spec.layered=!solid;var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
  var rim=new List<Vector3>();if(corners==6){for(int i=0;i<6;i++){float a=i*Mathf.PI/3;rim.Add(new Vector3(Mathf.Cos(a)*width/2,0,Mathf.Sin(a)*depth/2));}}else{float x=width/2,z=depth/2,c=Mathf.Min(width,depth)*.16f;rim.AddRange(new[]{new Vector3(-x+c,0,-z),new Vector3(x-c,0,-z),new Vector3(x,0,-z+c),new Vector3(x,0,z-c),new Vector3(x-c,0,z),new Vector3(-x+c,0,z),new Vector3(-x,0,z-c),new Vector3(-x,0,-z+c)});}
  int tiers=solid?1:12;for(int tier=0;tier<tiers;tier++){float low=tier/(float)tiers,high=(tier+1)/(float)tiers;for(int i=0;i<rim.Count;i++){var a=Vector3.Lerp(rim[i],Vector3.up*height,low);var b=Vector3.Lerp(rim[(i+1)%rim.Count],Vector3.up*height,low);var c=Vector3.Lerp(rim[(i+1)%rim.Count],Vector3.up*height,high);var d=Vector3.Lerp(rim[i],Vector3.up*height,high);if(!solid){a+=rim[i].normalized*.045f;b+=rim[(i+1)%rim.Count].normalized*.045f;}int k=vertices.Count;vertices.AddRange(new[]{a,d,c,b});uv.AddRange(new[]{new Vector2(i,low*4),new Vector2(i,high*4),new Vector2(i+1,high*4),new Vector2(i+1,low*4)});triangles.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});}}
  if(solid)for(int i=0;i<rim.Count;i++){int k=vertices.Count;vertices.AddRange(new[]{Vector3.zero,rim[i],rim[(i+1)%rim.Count]});uv.AddRange(new[]{Vector2.zero,Vector2.zero,Vector2.zero});triangles.AddRange(new[]{k,k+1,k+2});}var mesh=new Mesh{name="Layered palm hip roof"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=thatch;go.AddComponent<MeshCollider>().sharedMesh=mesh;
 }
 static void Arc(Transform t,string name,Vector3 center,float outerX,float outerZ,float innerX,float innerZ,float start,float end,float thickness,Material mat){
  var vertices=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();int count=Mathf.CeilToInt((end-start)/4);
  System.Action<Vector3,Vector3,Vector3,Vector3,Vector3> quad=(a,b,c,d,normal)=>{int k=vertices.Count;if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){var swap=b;b=d;d=swap;}vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{new Vector2(a.x,a.z),new Vector2(b.x,b.z),new Vector2(c.x,c.z),new Vector2(d.x,d.z)});indices.AddRange(new[]{k,k+1,k+2,k,k+2,k+3});};
  for(int i=0;i<count;i++){float a=Mathf.Lerp(start,end,i/(float)count)*Mathf.Deg2Rad,b=Mathf.Lerp(start,end,(i+1)/(float)count)*Mathf.Deg2Rad;var o=new Vector3(Mathf.Cos(a)*outerX,0,-Mathf.Sin(a)*outerZ);var p=new Vector3(Mathf.Cos(b)*outerX,0,-Mathf.Sin(b)*outerZ);var q=new Vector3(Mathf.Cos(a)*innerX,0,-Mathf.Sin(a)*innerZ);var r=new Vector3(Mathf.Cos(b)*innerX,0,-Mathf.Sin(b)*innerZ);var down=Vector3.down*thickness;quad(o,p,r,q,Vector3.up);quad(o+down,q+down,r+down,p+down,Vector3.down);quad(o,o+down,p+down,p,(o+p).normalized);if(innerX>0)quad(q,r,r+down,q+down,-(q+r).normalized);if(i==0)quad(o,q,q+down,o+down,new Vector3(-Mathf.Sin(a),0,-Mathf.Cos(a)));if(i==count-1)quad(p,p+down,r+down,r,new Vector3(Mathf.Sin(b),0,Mathf.Cos(b)));}
  var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();var go=new GameObject(name);go.transform.SetParent(t,false);go.transform.localPosition=center;go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;go.AddComponent<MeshCollider>().sharedMesh=mesh;
 }
}
}
