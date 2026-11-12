using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CoralBay.Building {
 // Builds combined geometry; the continuous collision deck has no gaps between planks.
 internal static class BoardwalkMeshBuilder {
  internal struct Opening { public float t, halfLength; public int side; }
  sealed class MeshWriter {
   public readonly List<Vector3> vertices=new List<Vector3>();
   public readonly List<Vector2> uv=new List<Vector2>();
   public readonly List<int>[] triangles;
   public MeshWriter(int materials) { triangles=new List<int>[materials]; for(int i=0;i<materials;i++)triangles[i]=new List<int>(); }
   public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int material) {
    int n=vertices.Count; vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
    uv.Add(Vector2.zero);uv.Add(Vector2.up);uv.Add(Vector2.one);uv.Add(Vector2.right);
    var t=triangles[material];t.Add(n);t.Add(n+1);t.Add(n+2);t.Add(n);t.Add(n+2);t.Add(n+3);
   }
   public void Box(Vector3 center,Vector3 half,int material) {
    var a=center-new Vector3(half.x,half.y,half.z);var b=center+new Vector3(half.x,half.y,half.z);
    Quad(new Vector3(a.x,b.y,a.z),new Vector3(a.x,b.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(b.x,b.y,a.z),material);
    Quad(new Vector3(a.x,a.y,b.z),new Vector3(a.x,a.y,a.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,a.y,b.z),material);
    Quad(new Vector3(a.x,a.y,a.z),new Vector3(a.x,a.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,b.y,a.z),material);
    Quad(new Vector3(b.x,a.y,b.z),new Vector3(b.x,a.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,b.y,b.z),material);
    Quad(new Vector3(b.x,a.y,a.z),new Vector3(a.x,a.y,a.z),new Vector3(a.x,b.y,a.z),new Vector3(b.x,b.y,a.z),material);
    Quad(new Vector3(a.x,a.y,b.z),new Vector3(b.x,a.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(a.x,b.y,b.z),material);
   }
   public void Rope(Vector3 a,Vector3 b,int material) {
    const int rings=6,sides=6;var horizontal=b-a;var side=Vector3.Cross(Vector3.up,horizontal).normalized;if(side.sqrMagnitude<.001f)return;
    for(int i=0;i<rings;i++) {
     float t0=i/(float)rings,t1=(i+1f)/rings;
     var c0=Vector3.Lerp(a,b,t0)+Vector3.up*(.69f-.64f*t0*(1-t0));var c1=Vector3.Lerp(a,b,t1)+Vector3.up*(.69f-.64f*t1*(1-t1));
     for(int j=0;j<sides;j++) { float u=j*Mathf.PI*2/sides,v=(j+1)*Mathf.PI*2/sides; var r0=(side*Mathf.Cos(u)+Vector3.up*Mathf.Sin(u))*.025f;var r1=(side*Mathf.Cos(v)+Vector3.up*Mathf.Sin(v))*.025f;Quad(c0+r0,c1+r0,c1+r1,c0+r1,material); }
    }
   }
   public void Apply(Mesh mesh) {
    mesh.Clear();mesh.indexFormat=IndexFormat.UInt32;mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=triangles.Length;
    for(int i=0;i<triangles.Length;i++)mesh.SetTriangles(triangles[i],i);mesh.RecalculateNormals();mesh.RecalculateBounds();
   }
  }
  static Vector3 Side(BuildingCurve curve,float t) {
   var d=curve.Evaluate(Mathf.Min(1,t+.001f))-curve.Evaluate(Mathf.Max(0,t-.001f));d.y=0;if(d.sqrMagnitude<.000001f)d=Vector3.forward;
   return Vector3.Cross(Vector3.up,d.normalized)*curve.data.width*.5f;
  }
  static bool Open(List<Opening> openings,float t,int side,float total) {
   foreach(var o in openings)if(o.side==side && Mathf.Abs(t-o.t)*total<=o.halfLength)return true;
   return false;
  }
  public static void Build(BuildingCurve curve,Mesh visual,Mesh collider,int woodMaterials,Vector3 extension,Vector3 endExtension,List<Opening> openings) {
   const int probeCount=256;var probe=new Vector3[probeCount+1];var distances=new float[probeCount+1];
   probe[0]=curve.Evaluate(0);for(int i=1;i<=probeCount;i++){probe[i]=curve.Evaluate(i/(float)probeCount);distances[i]=distances[i-1]+Vector3.Distance(probe[i-1],probe[i]);}
   float total=Mathf.Max(.01f,distances[probeCount]);int planks=Mathf.Clamp(Mathf.CeilToInt(total/.32f),2,1400);
   float TAt(float distance) {int low=0,high=probeCount;while(low+1<high){int m=(low+high)/2;if(distances[m]<distance)low=m;else high=m;}return (low+Mathf.InverseLerp(distances[low],distances[high],distance))/probeCount;}
   Vector3 Center(float t) {var p=curve.Evaluate(t);if(curve.HasLinkedParent||curve.HasStartAnchor)p.y-=.025f*(1-Mathf.Clamp01(t*12));if(curve.HasEndAnchor)p.y-=.025f*(1-Mathf.Clamp01((1-t)*12));return p;}
   var v=new MeshWriter(woodMaterials+1);var c=new MeshWriter(1);var rng=new System.Random(104);
   void AddPlank(Vector3 a,Vector3 b,Vector3 sa,Vector3 sb,bool first) {
    var al=a-sa;var ar=a+sa;var bl=b-sb;var br=b+sb;
    c.Quad(al,bl,br,ar,0);
    v.Quad(al+Vector3.down*.012f,bl+Vector3.down*.012f,br+Vector3.down*.012f,ar+Vector3.down*.012f,0);
    // Leave a thin groove between visible boards, but keep the collision deck continuous.
    float inset=first?0:.012f;var va=Vector3.Lerp(al,bl,inset);var vb=Vector3.Lerp(ar,br,inset);var vc=Vector3.Lerp(bl,al,.012f);var vd=Vector3.Lerp(br,ar,.012f);
    int shade=rng.Next(woodMaterials);v.Quad(va,vc,vd,vb,shade);
    var down=Vector3.down*.20f;v.Quad(al+down,bl+down,bl,al,0);v.Quad(ar,br,br+down,ar+down,0);v.Quad(ar+down,br+down,bl+down,al+down,0);
   }
   // The overlap is made of normal-sized boards rather than stretching the first one.
   int extensionPlanks=(curve.HasLinkedParent||curve.HasStartAnchor) && extension.sqrMagnitude>.000001f ? Mathf.Clamp(Mathf.CeilToInt(extension.magnitude/.32f),1,1400) : 0;
   var start=Center(0);var startSide=Side(curve,0);
   for(int i=0;i<extensionPlanks;i++) {
    var a=start+extension*(1-i/(float)extensionPlanks);var b=start+extension*(1-(i+1f)/extensionPlanks);
    AddPlank(a,b,startSide,startSide,i==0);
   }
   for(int i=0;i<planks;i++) {
    float ta=TAt(total*i/planks),tb=TAt(total*(i+1)/planks);
    AddPlank(Center(ta),Center(tb),Side(curve,ta),Side(curve,tb),i==0 && extensionPlanks==0);
   }
   int endPlanks=curve.HasEndAnchor && endExtension.sqrMagnitude>.000001f ? Mathf.Clamp(Mathf.CeilToInt(endExtension.magnitude/.32f),1,1400) : 0;
   var end=Center(1);var endSide=Side(curve,1);
   for(int i=0;i<endPlanks;i++)AddPlank(end+endExtension*(i/(float)endPlanks),end+endExtension*((i+1f)/endPlanks),endSide,endSide,false);
   // Support posts and rails are combined, and openings remove rails where branches join.
   int stations=Mathf.Clamp(Mathf.CeilToInt(total/1.6f),1,700);
   for(int side=-1;side<=1;side+=2) {
    Vector3 previous=default;bool hasPrevious=false;
    for(int i=0;i<=stations;i++) {
     float t=TAt(total*i/stations);var center=curve.Evaluate(t);var p=center+Side(curve,t)*side;
     bool opening=Open(openings,t,side,total) || ((curve.HasLinkedParent||curve.HasStartAnchor) && i==0) || (curve.HasEndAnchor && i==stations);
     if(opening){hasPrevious=false;continue;}
     v.Box(p+Vector3.up*.39f,new Vector3(.0675f,.39f,.0675f),0);
     if(i%2==0)v.Box(p-Vector3.up*1.8f,new Vector3(.10f,1.8f,.10f),0);
     if(hasPrevious) {
      float previousT=TAt(total*(i-1)/stations);bool blocked=false;
      foreach(var o in openings)if(o.side==side && o.t>=previousT-o.halfLength/total && o.t<=t+o.halfLength/total){blocked=true;break;}
      if(!blocked)v.Rope(previous,p,woodMaterials);
     }
     previous=p;hasPrevious=true;
    }
   }
   v.Apply(visual);c.Apply(collider);
  }
 }
}
