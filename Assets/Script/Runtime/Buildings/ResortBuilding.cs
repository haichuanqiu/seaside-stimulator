using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[Serializable] public class RoomBlock {
 public string uid;
 public int storey;public Vector3 origin; public Vector3 size=new Vector3(6,3.3f,6);
 public Vector3 Min=>origin-new Vector3(size.x/2,0,size.z/2);
 public Vector3 Max=>origin+new Vector3(size.x/2,size.y,size.z/2);
 public bool Contains(Vector3 p){var a=Min;var b=Max;return p.x>a.x-.0001f&&p.x<b.x+.0001f&&p.y>a.y-.0001f&&p.y<b.y+.0001f&&p.z>a.z-.0001f&&p.z<b.z+.0001f;}
 public bool TryOpeningFace(WindowOpening opening,bool requireAlongBounds,out int axis,out int sign){
  axis=-1;sign=1;
  if(opening.anchor.y<Min.y||opening.anchor.y>=Max.y)return false;
  foreach(int candidateAxis in new[]{0,2})foreach(int candidateSign in new[]{-1,1}){
   float plane=candidateSign<0?Min[candidateAxis]:Max[candidateAxis];
   if(opening.wall!=ResortBuilding.PlaneIndex(candidateAxis,candidateSign,plane))continue;
   int along=candidateAxis==0?2:0;
   if(requireAlongBounds&&(opening.anchor[along]<Min[along]||opening.anchor[along]>Max[along]))continue;
   axis=candidateAxis;sign=candidateSign;
  }
  return axis>=0;
 }
 public static RoomBlock Base()=>YachtConfiguration.Copy(ResortContentLibrary.Current.Get(0).template.blocks[0]);
}
// Coordinate-compressed solid union. Only occupied/empty boundaries are built:
// Horizontal overlaps remove partitions. Each room keeps its own bottom floor,
// including inside a vertically connected volume; negative-space items can cut it.
public class ResortBuilding:MonoBehaviour {
 public List<RoomBlock> blocks;public List<WindowOpening> windows;
 readonly List<BuildingSurface> surfaces=new List<BuildingSurface>();
 [SerializeField] Material wallMat,floorMat,roofMat;
 public int FaceCount=>surfaces.Count;
 public int MaxLevel {get{float y=.26f;foreach(var b in blocks)y=Mathf.Max(y,b.Max.y);return Mathf.Max(0,Mathf.CeilToInt((y-.26f-.01f)/3.3f)-1);}}
 public Bounds LocalBounds {get{var b=new Bounds(blocks[0].origin,Vector3.zero);foreach(var r in blocks){b.Encapsulate(r.Min);b.Encapsulate(r.Max);}return b;}}
 public static int PlaneIndex(int axis,int sign,float plane)=>1000+(axis*2+(sign>0?1:0))*200001+Mathf.RoundToInt(plane*1000)+100000;
 public bool Contains(Vector3 p){foreach(var b in blocks)if(b.Contains(p))return true;return false;}
 public void Initialize(List<RoomBlock> rooms,List<WindowOpening> openings){
  blocks=rooms;windows=openings;
  if(!wallMat){var source=ResortContentLibrary.Current.Visual(0).GetComponent<ResortBuilding>();wallMat=source.wallMat;floorMat=source.floorMat;roofMat=source.roofMat;}
  Rebuild();
 }
 public void Rebuild(){
  // Preserve windows in house-local coordinates before replacing the original walls.
  foreach(var wall in GetComponentsInChildren<ResortWall>(true))foreach(var o in windows)if(o.wall==wall.index&&!o.anchored){
   o.anchor=transform.InverseTransformPoint(wall.transform.TransformPoint(new Vector3(o.x,o.y,0)));o.anchored=true;
   var n=transform.InverseTransformDirection(wall.transform.forward);int axis=Mathf.Abs(n.x)>.5f?0:2;int sign=n[axis]>0?1:-1;o.wall=PlaneIndex(axis,sign,o.anchor[axis]);
  }
  var remove=new List<GameObject>();
  foreach(Transform c in transform)if(c.GetComponent<BuildingSurface>()||c.GetComponent<ResortWall>()||c.name=="Roof"||c.name=="Ceiling"||c.name=="Front post"||c.name=="Window")remove.Add(c.gameObject);
  foreach(var go in remove){var w=go.GetComponent<ResortWall>();if(w)w.ShowFootprint(false);go.SetActive(false);Destroy(go);}surfaces.Clear();
  var coords=new[]{new List<float>(),new List<float>(),new List<float>()};
  foreach(var b in blocks)for(int a=0;a<3;a++){coords[a].Add(b.Min[a]);coords[a].Add(b.Max[a]);}
  var bounds=LocalBounds;for(int level=0;level<=MaxLevel+1;level++){float y=.26f+level*3.3f;if(y>bounds.min.y&&y<bounds.max.y)coords[1].Add(y);}
  for(int a=0;a<3;a++){coords[a].Sort();for(int i=coords[a].Count-1;i>0;i--)if(Mathf.Abs(coords[a][i]-coords[a][i-1])<.0005f)coords[a].RemoveAt(i);}
  int[] count={coords[0].Count-1,coords[1].Count-1,coords[2].Count-1};
  var occupied=new bool[count[0],count[1],count[2]];
  for(int x=0;x<count[0];x++)for(int y=0;y<count[1];y++)for(int z=0;z<count[2];z++)occupied[x,y,z]=Contains(new Vector3((coords[0][x]+coords[0][x+1])/2,(coords[1][y]+coords[1][y+1])/2,(coords[2][z]+coords[2][z+1])/2));
  for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2){
   int u=(axis+1)%3,v=(axis+2)%3;
   for(int plane=0;plane<=count[axis];plane++){
    var mask=new bool[count[u],count[v]];
    for(int i=0;i<count[u];i++)for(int j=0;j<count[v];j++){
     int[] inside=new int[3],outside=new int[3];inside[u]=outside[u]=i;inside[v]=outside[v]=j;inside[axis]=sign>0?plane-1:plane;outside[axis]=sign>0?plane:plane-1;
     mask[i,j]=Occupied(occupied,inside,count)&&!Occupied(occupied,outside,count);
     if(axis==1&&sign<0&&Occupied(occupied,inside,count)){
      var floorPoint=new Vector3((coords[0][inside[0]]+coords[0][inside[0]+1])/2,coords[1][plane],(coords[2][inside[2]]+coords[2][inside[2]+1])/2);
      mask[i,j]|=RoomFloorAt(blocks,floorPoint);
     }
    }
    for(int j=0;j<count[v];j++)for(int i=0;i<count[u];i++)if(mask[i,j]){
     int w=1,h=1;
     while(i+w<count[u]&&mask[i+w,j]&&!FloorBoundary(u,coords[u][i+w]))w++;
     bool extend=true;while(j+h<count[v]&&extend&&!FloorBoundary(v,coords[v][j+h])){for(int k=0;k<w;k++)if(!mask[i+k,j+h]){extend=false;break;}if(extend)h++;}
     for(int a=0;a<w;a++)for(int b=0;b<h;b++)mask[i+a,j+b]=false;
     var min=Vector3.zero;var max=Vector3.zero;min[axis]=max[axis]=coords[axis][plane];min[u]=coords[u][i];max[u]=coords[u][i+w];min[v]=coords[v][j];max[v]=coords[v][j+h];BuildFace(axis,sign,min,max);
    }
   }
  }
 }
 public static bool RoomFloorAt(List<RoomBlock> rooms,Vector3 point){foreach(var block in rooms)if(Mathf.Abs(point.y-block.origin.y)<.0005f&&point.x>block.Min.x-.0001f&&point.x<block.Max.x+.0001f&&point.z>block.Min.z-.0001f&&point.z<block.Max.z+.0001f)return true;return false;}
 bool FloorBoundary(int axis,float y){if(axis!=1)return false;if(Mathf.Abs((y-.26f)/3.3f-Mathf.Round((y-.26f)/3.3f))<.001f)return true;foreach(var b in blocks)if(Mathf.Abs(b.origin.y-y)<.001f)return true;return false;}
 static bool Occupied(bool[,,] grid,int[] p,int[] count)=>p[0]>=0&&p[1]>=0&&p[2]>=0&&p[0]<count[0]&&p[1]<count[1]&&p[2]<count[2]&&grid[p[0],p[1],p[2]];
 void BuildFace(int axis,int sign,Vector3 min,Vector3 max){
  Vector3 center=(min+max)/2,size=max-min;GameObject go;ResortWall wall=null;
  if(axis==1){
   go=ResortGeometry.Part(transform,sign>0?"Module roof":"Module floor",center-Vector3.up*.05f,new Vector3(size.x,.1f,size.z),sign>0?roofMat:floorMat);
  }else{
   float yaw=axis==0?sign*90:sign>0?0:180;
   wall=ResortWall.Create(transform,PlaneIndex(axis,sign,center[axis]),center,yaw,axis==0?size.z:size.x,wallMat,size.y,true);
   wall.openings=windows;wall.Rebuild();go=wall.gameObject;
  }
  var surface=go.AddComponent<BuildingSurface>();surface.axis=axis;surface.sign=sign;surface.bottom=min.y;surface.top=max.y;surface.normal=axis==0?Vector3.right*sign:axis==1?Vector3.up*sign:Vector3.forward*sign;surface.wall=wall;surfaces.Add(surface);
 }
 bool OccludesInterior(BuildingSurface surface,Vector3 view,float floor){
  float sampleY=floor+.2f,plane=surface.top;
  if(plane<=sampleY||plane>=view.y-.01f)return false;
  float t=(plane-view.y)/(sampleY-view.y);if(t<=0||t>=1)return false;
  var p=surface.transform.localPosition;var size=surface.transform.localScale;
  var slab=new Rect(p.x-size.x/2,p.z-size.z/2,size.x,size.z);
  foreach(var block in blocks){
   if(block.Min.y>sampleY||block.Max.y<sampleY)continue;
   var a=new Vector2(view.x+(block.Min.x-view.x)*t,view.z+(block.Min.z-view.z)*t);
   var b=new Vector2(view.x+(block.Max.x-view.x)*t,view.z+(block.Max.z-view.z)*t);
   if(slab.Overlaps(Rect.MinMaxRect(a.x,a.y,b.x,b.y)))return true;
  }
  return false;
 }
 public void SetCutaway(bool cut,int level,Camera camera,bool windowTool,float customFloor=float.NaN,bool floorFocus=false){
  float floor=float.IsNaN(customFloor)?.26f+level*3.3f:customFloor;
  Vector3 view=transform.InverseTransformPoint(camera.transform.position);
  foreach(var surface in surfaces){
   bool visible=true;
   if(cut){
    if(surface.axis==1){
     // Open roofs throughout the building. Upper floor plates are removed only
     // where their perspective projection masks the edited interior below.
     visible=surface.top<=floor+.03f||(surface.sign<0&&(floorFocus||!OccludesInterior(surface,view,floor)));
    }else if(!windowTool){
     var p=surface.transform.localPosition;
     visible=Vector3.Dot(surface.normal,new Vector3(view.x-p.x,0,view.z-p.z))<=.2f;
    }
   }
   surface.gameObject.SetActive(visible);
   if(surface.wall)surface.wall.ShowFootprint(cut&&!visible);
  }
 }
}
}


