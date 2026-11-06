using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
// Coordinate-compressed solid union. Only occupied/empty boundaries are built:
// Horizontal overlaps remove partitions. Each room keeps its own bottom floor,
// including inside a vertically connected volume; negative-space items can cut it.
public partial class ResortBuilding:MonoBehaviour {
 [NonSerialized] BuildingData data=new BuildingData();
 public List<RoomBlock> blocks=>data.roomBlocks;
 public List<WindowOpening> windows=>data.openings;
 public List<InteriorWallData> interiorWalls=>data.partitions;
 List<Storey> storeys=>data.storeys;
 readonly List<BuildingSurface> surfaces=new List<BuildingSurface>();
 [SerializeField] Material wallMat,floorMat,roofMat;
 public int FaceCount=>surfaces.Count;
 public int MaxLevel=>Mathf.Max(0,(storeys?.Count??1)-1);
 public Bounds LocalBounds {get{if(blocks==null||blocks.Count==0)return new Bounds(Vector3.zero,Vector3.zero);var b=new Bounds(blocks[0].origin,Vector3.zero);foreach(var r in blocks){b.Encapsulate(r.Min);b.Encapsulate(r.Max);}return b;}}
 public bool Contains(Vector3 p){foreach(var b in blocks)if(b.Contains(p))return true;return false;}
 public void Initialize(BuildingData value){if(value==null)throw new ArgumentNullException(nameof(value));value.Normalize();data=value;InitializeMaterials();Rebuild();}
 public void Initialize(List<RoomBlock> rooms,List<WindowOpening> openings,List<InteriorWallData> partitions=null,List<Storey> levels=null){
  Initialize(new BuildingData{roomBlocks=rooms,openings=openings,partitions=partitions,storeys=levels});
 }
 void InitializeMaterials(){
  if(!wallMat){var content=ResortContentLibrary.Current;wallMat=content.buildingWallMaterial?content.buildingWallMaterial:content.primitiveMaterial;floorMat=content.buildingFloorMaterial?content.buildingFloorMaterial:content.primitiveMaterial;roofMat=content.buildingRoofMaterial?content.buildingRoofMaterial:content.primitiveMaterial;}
 }
 public void Rebuild(){
  // Preserve windows in house-local coordinates before replacing the original walls.
  foreach(var wall in GetComponentsInChildren<ResortWall>(true))foreach(var o in windows)if(o.wall==wall.index&&!o.anchored){
   o.anchor=transform.InverseTransformPoint(wall.transform.TransformPoint(new Vector3(o.x,o.y,0)));o.anchored=true;
   var n=transform.InverseTransformDirection(wall.transform.forward);o.wall=BuildingGeometry.WallPlaneIndex(n,o.anchor);
  }
  ClearGeneratedSurfaces();
  if(blocks!=null&&blocks.Count>0){if(blocks.Exists(block=>Mathf.Abs(Mathf.DeltaAngle(0,block.rotation))>.0001f))BuildRotatedEnvelope();else BuildAxisAlignedEnvelope();}
  BuildPartitions();
 }
 public void ClearGeneratedSurfaces(){
  var remove=new List<GameObject>();
  foreach(Transform c in transform)if(c.GetComponent<BuildingSurface>()||c.GetComponent<InteriorWallIdentity>())remove.Add(c.gameObject);
  foreach(var go in remove){var surface=go.GetComponent<BuildingSurface>();if(surface)surface.retired=true;var partition=go.GetComponent<InteriorWallIdentity>();if(partition)partition.retired=true;var w=go.GetComponent<ResortWall>();if(w)w.ShowFootprint(false);go.SetActive(false);if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);}surfaces.Clear();
 }
 void BuildAxisAlignedEnvelope(){
  var coords=new[]{new List<float>(),new List<float>(),new List<float>()};
  foreach(var b in blocks)for(int a=0;a<3;a++){coords[a].Add(b.Min[a]);coords[a].Add(b.Max[a]);}
  var bounds=LocalBounds;if(storeys!=null)foreach(var level in storeys)if(level.height>bounds.min.y&&level.height<bounds.max.y)coords[1].Add(level.height);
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
 void BuildPartitions(){
  if(interiorWalls!=null)for(int i=0;i<interiorWalls.Count;i++){
   var data=interiorWalls[i];if(string.IsNullOrEmpty(data.uid))data.uid=Guid.NewGuid().ToString("N");int wallIndex=-100000-i;var wall=ResortWall.Create(transform,wallIndex,data.position+Vector3.up*(data.height/2),data.rotation,data.width,wallMat,data.height);
   wall.name=data.name;wall.gameObject.AddComponent<InteriorWallIdentity>().uid=data.uid;foreach(var opening in data.openings){opening.wall=wallIndex;opening.anchored=false;}wall.openings=data.openings;wall.Rebuild();
  }
 }
 public void RemoveUnhostedOpenings(){
  if(windows==null||windows.Count==0)return;
  int removed=windows.RemoveAll(opening=>!surfaces.Exists(surface=>surface&&!surface.retired&&!surface.removed&&surface.wall&&surface.wall.HostsOpening(opening)));
  if(removed>0)foreach(var surface in surfaces)if(surface&&surface.wall&&!surface.retired&&!surface.removed)surface.wall.Rebuild();
 }
 public static bool RoomFloorAt(List<RoomBlock> rooms,Vector3 point){foreach(var block in rooms)if(Mathf.Abs(point.y-block.origin.y)<.0005f&&point.x>block.Min.x-.0001f&&point.x<block.Max.x+.0001f&&point.z>block.Min.z-.0001f&&point.z<block.Max.z+.0001f)return true;return false;}
 bool FloorBoundary(int axis,float y){if(axis!=1)return false;if(storeys!=null)foreach(var level in storeys)if(Mathf.Abs(level.height-y)<.001f)return true;foreach(var b in blocks)if(Mathf.Abs(b.origin.y-y)<.001f)return true;return false;}
 static bool Occupied(bool[,,] grid,int[] p,int[] count)=>p[0]>=0&&p[1]>=0&&p[2]>=0&&p[0]<count[0]&&p[1]<count[1]&&p[2]<count[2]&&grid[p[0],p[1],p[2]];
 void BuildFace(int axis,int sign,Vector3 min,Vector3 max){
  Vector3 center=(min+max)/2,size=max-min;GameObject go;ResortWall wall=null;
  if(axis==1){
   go=ResortGeometry.Part(transform,sign>0?"Module roof":"Module floor",center-Vector3.up*(ResortWall.FloorThickness/2),new Vector3(size.x,ResortWall.FloorThickness,size.z),sign>0?roofMat:floorMat);
   var solid=go.GetComponent<CuttableSolid>()??go.AddComponent<CuttableSolid>();solid.axis=CutAxis.Y;
  }else{
   float yaw=axis==0?sign*90:sign>0?0:180;
   wall=ResortWall.Create(transform,BuildingGeometry.PlaneIndex(axis,sign,center[axis]),center,yaw,axis==0?size.z:size.x,wallMat,size.y,true);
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
  if (surface.polygon){var b = surface.ownedMesh.bounds; slab = Rect.MinMaxRect(p.x+b.min.x,p.z+b.min.z,p.x+b.max.x,p.z+b.max.z);}
  foreach(var block in blocks){
   if(block.Min.y>sampleY||block.Max.y<sampleY)continue;
   var a=new Vector2(view.x+(block.Min.x-view.x)*t,view.z+(block.Min.z-view.z)*t);
   var b=new Vector2(view.x+(block.Max.x-view.x)*t,view.z+(block.Max.z-view.z)*t);
   if(slab.Overlaps(Rect.MinMaxRect(a.x,a.y,b.x,b.y)))return true;
  }
  return false;
 }
 public void SetCutaway(bool cut,int level,Camera camera,bool windowTool,float customFloor=float.NaN,bool floorFocus=false){
  float floor=float.IsNaN(customFloor)?storeys!=null&&level>=0&&level<storeys.Count?storeys[level].height:blocks.Count>0?blocks[0].origin.y:0:customFloor;
  Vector3 view=transform.InverseTransformPoint(camera.transform.position);
  foreach(var surface in surfaces){
   bool visible=!surface.removed;
   if(cut&&visible){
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
   if(surface.wall)surface.wall.ShowFootprint(!surface.removed&&cut&&!visible);
  }
 }
}
}


