using UnityEngine;
namespace Seaside {
public static partial class ResortGeometry {
 public static Material Mat(string hex, float smooth=.25f) { var m=new Material(Shader.Find("Universal Render Pipeline/Lit")); ColorUtility.TryParseHtmlString(hex,out var c); m.color=c; m.SetFloat("_Smoothness",smooth); return m; }
 static Material wood, cream, straw, water, green, cloth, dark;
 static void Init(){if(wood)return;wood=Mat("#A57850");cream=Mat("#F8EDD5");straw=Mat("#C5A365");straw.SetFloat("_Cull",0);straw.doubleSidedGI=true;water=Mat("#39CED1",.9f);green=Mat("#498968");cloth=Mat("#E4E8DF");dark=Mat("#3E5652");}
 public static GameObject Part(Transform p,string name,Vector3 pos,Vector3 scale,Material mat,PrimitiveType type=PrimitiveType.Cube){var o=GameObject.CreatePrimitive(type);o.name=name;o.transform.SetParent(p,false);o.transform.localPosition=pos;o.transform.localScale=scale;o.GetComponent<Renderer>().sharedMaterial=mat;if(type==PrimitiveType.Cube)CuttableSolid.Register(o,name);if(type==PrimitiveType.Sphere){var sphere=o.GetComponent<Collider>();if(sphere){sphere.enabled=false;UnityEngine.Object.Destroy(sphere);}if(name!="Lagoon")o.AddComponent<MeshCollider>().sharedMesh=o.GetComponent<MeshFilter>().sharedMesh;}return o;}
 static void Beam(Transform p,Vector3 a,Vector3 b,float width,Material m){var o=Part(p,"Beam",(a+b)/2,new Vector3(width,(a-b).magnitude/2,width),m,PrimitiveType.Cylinder);o.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);}
 public static GameObject Create(int id){if(id==32||id==33)return CreateWaterVillaPreview(id);if(id==31)return CreateEntrance();if(id==4)return BezierBoardwalk.Create(BezierBoardwalk.Default(),3);if(id==30)return ResortFloorSpace.Create();if(id==29)return ResortWall.Frame(1.3f,2.4f,Mat("#9C7048"),true,false,true);if(id==17)return LagoonPalace.Create();if(id>=18&&id!=20&&id!=27)return LagoonPalace.CreatePart(id);Init();var root=new GameObject(Names[id]);var t=root.transform;
 switch(id){
 case 0:
  Part(t,"Deck",new Vector3(0,.12f,0),new Vector3(9,.24f,8),wood);
  for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Part(t,"Stilt",new Vector3(x*3.8f,-1.8f,z*3.2f),new Vector3(.25f,4,.25f),wood);
  var rooms=ResortRoomDefaults.Blocks();
  root.AddComponent<ResortBuilding>().Initialize(rooms,new System.Collections.Generic.List<WindowOpening>{ResortRoomDefaults.FrontDoor(rooms[0])});
  for(int i=0;i<8;i++)Thatch(t,i);
  for(int i=0;i<20;i++)Part(t,"Deck seam",new Vector3(-4.3f+i*.45f,.247f,0),new Vector3(.018f,.008f,8),straw);
  var bed=Create(5);bed.transform.SetParent(t,false);bed.transform.localPosition=new Vector3(0,.26f,.8f);break;
 case 1:
  Part(t,"Pool shell",new Vector3(0,.25f,0),new Vector3(6,.5f,4.5f),cream);Part(t,"Pool water",new Vector3(0,.52f,0),new Vector3(5.5f,.04f,4),water);
  for(int i=0;i<2;i++)Beam(t,new Vector3(2.4f,.5f,-.6f+i*.65f),new Vector3(2.4f,1.2f,-.6f+i*.65f),.06f,dark);break;
 case 2: UnityEngine.Object.Destroy(root);return BezierWaterSlide.Create(BezierWaterSlide.Default(),1.5f);
 case 3:
  for(int s=-1;s<=1;s+=2){Beam(t,new Vector3(s*2,0,-1.5f),new Vector3(s*2,0,1.5f),.09f,wood);Beam(t,new Vector3(-2,0,s*1.5f),new Vector3(2,0,s*1.5f),.09f,wood);}
  for(int i=0;i<=16;i++){float x=-2+i*.25f;Beam(t,new Vector3(x,0,-1.5f),new Vector3(x,0,1.5f),.018f,cloth);}for(int i=0;i<=12;i++){float z=-1.5f+i*.25f;Beam(t,new Vector3(-2,0,z),new Vector3(2,0,z),.018f,cloth);}break;
 case 5: Part(t,"Bed frame",new Vector3(0,.35f,0),new Vector3(2.4f,.6f,2.8f),wood);Part(t,"Mattress",new Vector3(0,.76f,0),new Vector3(2.25f,.3f,2.6f),cloth);Part(t,"Throw",new Vector3(0,.93f,-.6f),new Vector3(2.26f,.04f,1.2f),green);for(int s=-1;s<=1;s+=2)Part(t,"Pillow",new Vector3(s*.56f,.99f,.8f),new Vector3(.9f,.18f,.5f),cream);break;
 case 6:Part(t,"Sofa base",new Vector3(0,.4f,0),new Vector3(2.9f,.65f,1.2f),wood);Part(t,"Seat",new Vector3(0,.8f,-.1f),new Vector3(2.6f,.24f,1),cloth);Part(t,"Back",new Vector3(0,1.1f,.5f),new Vector3(2.8f,.8f,.22f),cloth);break;
 case 7:Part(t,"Table top",new Vector3(0,.85f,0),new Vector3(1.8f,.12f,1.2f),wood);for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Part(t,"Leg",new Vector3(x*.7f,.4f,z*.4f),new Vector3(.1f,.8f,.1f),wood);break;
 case 8:Part(t,"Lounger",new Vector3(0,.4f,0),new Vector3(.9f,.18f,2.3f),cream);var back=Part(t,"Reclined back",new Vector3(0,.7f,.8f),new Vector3(.9f,.13f,.9f),cloth);back.transform.localEulerAngles=new Vector3(-30,0,0);for(int s=-1;s<=1;s+=2)Part(t,"Foot",new Vector3(0,.15f,s*.8f),new Vector3(.7f,.35f,.12f),wood);break;
 case 9:Beam(t,Vector3.zero,new Vector3(.35f,5.5f,0),.22f,wood);for(int i=0;i<9;i++){float a=i*Mathf.PI*2/9;var leaf=Part(t,"Palm frond",new Vector3(Mathf.Sin(a)*1.2f,5.3f,Mathf.Cos(a)*1.2f),new Vector3(.65f,.12f,3.5f),green,PrimitiveType.Sphere);leaf.transform.localRotation=Quaternion.Euler(18,a*Mathf.Rad2Deg,0);}break;
 case 10:Beam(t,Vector3.zero,Vector3.up*2.6f,.055f,wood);Part(t,"Parasol",Vector3.up*2.6f,new Vector3(3.4f,.35f,3.4f),cream,PrimitiveType.Sphere);break;
 case 27:for(int i=0;i<8;i++)Thatch(t,i);foreach(Transform part in t)part.localPosition=Vector3.down*3.56f;break;
 case 15:Cone(t);break;
 case 16:
  Part(t,"Balcony floor",new Vector3(0,-.1f,0),new Vector3(7,.2f,4),wood);
  for(int side=-1;side<=1;side+=2)Part(t,"Balcony rail",new Vector3(side*3.4f,.65f,0),new Vector3(.1f,1.3f,4),cream);
  Part(t,"Balcony rail",new Vector3(0,.65f,-1.95f),new Vector3(6.8f,1.3f,.1f),cream);break;
 case 14:Part(t,"Floating floor",new Vector3(0,-.06f,0),new Vector3(6,.12f,6),wood);for(int i=0;i<15;i++)Part(t,"Floor seam",new Vector3(-2.8f+i*.4f,.003f,0),new Vector3(.012f,.006f,6),straw);break;
 case 11:Part(t,"Planter",Vector3.up*.3f,new Vector3(.65f,.6f,.65f),cream,PrimitiveType.Cylinder);for(int i=0;i<5;i++){var leaf=Part(t,"Leaves",new Vector3(Mathf.Sin(i)*.2f,.85f,Mathf.Cos(i)*.2f),new Vector3(.3f,1,.3f),green,PrimitiveType.Sphere);leaf.transform.localEulerAngles=new Vector3(i*7,0,i*12);}break;
 }
 if(id==3)NegativeSpaceSource.AddNet(root);return root;}
 static void Thatch(Transform parent,int tier){const int n=64;var v=new Vector3[n*2+2];var uv=new Vector2[v.Length];var tri=new int[n*6];float radius=4.7f-tier*.49f;for(int i=0;i<=n;i++){float a=i*Mathf.PI*2/n;float jitter=Mathf.Sin(i*12.7f)*.035f;v[i*2]=new Vector3(Mathf.Sin(a)*(radius+jitter),3.45f+tier*.29f,Mathf.Cos(a)*(radius+jitter)*.92f);v[i*2+1]=new Vector3(Mathf.Sin(a)*(radius-.65f),3.9f+tier*.29f,Mathf.Cos(a)*(radius-.65f)*.92f);uv[i*2]=new Vector2(i/8f,0);uv[i*2+1]=new Vector2(i/8f,1);if(i<n){int k=i*6,j=i*2;tri[k]=j;tri[k+1]=j+1;tri[k+2]=j+2;tri[k+3]=j+2;tri[k+4]=j+1;tri[k+5]=j+3;}}for(int k=0;k<tri.Length;k+=3){int swap=tri[k];tri[k]=tri[k+2];tri[k+2]=swap;}var mesh=new Mesh{name="Layered thatch"};mesh.vertices=v;mesh.uv=uv;mesh.triangles=tri;mesh.RecalculateNormals();var o=new GameObject("Roof");o.transform.SetParent(parent,false);o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterial=straw;o.AddComponent<MeshCollider>().sharedMesh=mesh;}
 static void Cone(Transform parent){
  const int count=64;var vertices=new System.Collections.Generic.List<Vector3>();var indices=new System.Collections.Generic.List<int>();
  for(int i=0;i<count;i++){float a=i*Mathf.PI*2/count,b=(i+1)*Mathf.PI*2/count;var p=new Vector3(Mathf.Cos(a)*4,0,Mathf.Sin(a)*4);var q=new Vector3(Mathf.Cos(b)*4,0,Mathf.Sin(b)*4);int k=vertices.Count;vertices.Add(p);vertices.Add(Vector3.up*3);vertices.Add(q);vertices.Add(p);vertices.Add(q);vertices.Add(Vector3.zero);for(int j=0;j<6;j++)indices.Add(k+j);}
  var mesh=new Mesh{name="Conical roof"};mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();var go=new GameObject("Conical roof");go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=straw;go.AddComponent<MeshCollider>().sharedMesh=mesh;
 }
 public static readonly string[] Names=ResortItemCatalog.Names;
}
}





