using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CoralBayNext.Model.Buildings;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class BoardwalkViewCurrent:MonoBehaviour
    {
        public const float DeckHeight = .27f;
        public Material[] plankShades;
        public Material ropeMaterial;
        [Min(.1f)] public float postSpacing=1.6f;
        [Min(0)] public float junctionMinDistance=.6f;
        Mesh mesh;string last;BuildingDocument document;PathAnchorResolver resolver;
        public void Sync(BoardwalkNode node,BoardwalkDefinition definition,BuildingDocument source=null,PathAnchorResolver anchorResolver=null)
        {
            if(source!=null)document=source;if(anchorResolver!=null)resolver=anchorResolver;if(resolver==null)throw new System.InvalidOperationException("Missing path anchor resolver.");
            var points=resolver.LocalPoints(node);var signature=new StringBuilder(node.width.ToString("R",CultureInfo.InvariantCulture));foreach(var p in points)signature.Append('|').Append(p.x.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(p.z.ToString("R",CultureInfo.InvariantCulture));
            var firstTarget=node.points[0].target;if(firstTarget!=null)
            {
                signature.Append("|linked:").Append(firstTarget.anchor).Append(':').Append(firstTarget.targetId).Append(':').Append(node.transform.yaw.ToString("R",CultureInfo.InvariantCulture)).Append(':').Append(node.transform.scale.ToString("R",CultureInfo.InvariantCulture));
                if(firstTarget.anchor=="edge"&&document?.Find(firstTarget.targetId) is BoardwalkNode targetPath){signature.Append(":").Append(targetPath.width.ToString("R",CultureInfo.InvariantCulture)).Append(":").Append(targetPath.transform.scale.ToString("R",CultureInfo.InvariantCulture));foreach(var pp in resolver.LocalPoints(targetPath))signature.Append(":").Append(pp.x.ToString("R",CultureInfo.InvariantCulture)).Append(",").Append(pp.y.ToString("R",CultureInfo.InvariantCulture)).Append(",").Append(pp.z.ToString("R",CultureInfo.InvariantCulture));int i=targetPath.points.FindIndex(p=>p.id==firstTarget.pointId);if(i>=0&&i+1<targetPath.points.Count){var direction=resolver.At(targetPath,i,firstTarget.t,firstTarget.side).direction;signature.Append(':').Append(direction.x.ToString("R",CultureInfo.InvariantCulture)).Append(':').Append(direction.z.ToString("R",CultureInfo.InvariantCulture));}}
            }
            if(document!=null)foreach(var candidate in document.nodes)if(candidate is BoardwalkNode child)foreach(var point in child.points){var target=point.target;if(target!=null&&target.anchor=="edge"&&target.targetId==node.id)signature.Append("|opening:").Append(target.pointId).Append(':').Append(target.endPointId).Append(':').Append(target.t.ToString("R",CultureInfo.InvariantCulture)).Append(':').Append(target.side).Append(':').Append((child.width*child.transform.scale/node.transform.scale).ToString("R",CultureInfo.InvariantCulture));}
            if(document!=null)foreach(var candidate in document.nodes)if(candidate is BoardwalkNode child)foreach(var point in child.points)if(point.target!=null&&point.target.anchor=="edge"&&point.target.targetId==node.id){signature.Append("|branch:").Append(child.transform.yaw.ToString("R",CultureInfo.InvariantCulture));foreach(var cp in resolver.LocalPoints(child))signature.Append(":").Append(cp.x.ToString("R",CultureInfo.InvariantCulture)).Append(",").Append(cp.z.ToString("R",CultureInfo.InvariantCulture));}signature.Append("|rail:").Append(postSpacing.ToString("R",CultureInfo.InvariantCulture)).Append(":").Append(junctionMinDistance.ToString("R",CultureInfo.InvariantCulture)).Append(":").Append(node.transform.scale.ToString("R",CultureInfo.InvariantCulture));string key=signature.ToString();if(key==last)return;last=key;
            var samples=new List<Vector3>();const int probeCount=256;var probe=new Vector3[probeCount+1];var distances=new float[probeCount+1];
            probe[0]=PathAnchorResolver.EvaluatePoints(points,0);for(int i=1;i<=probeCount;i++){probe[i]=PathAnchorResolver.EvaluatePoints(points,i/(float)probeCount);distances[i]=distances[i-1]+Vector3.Distance(probe[i-1],probe[i]);}
            float length=Mathf.Max(.01f,distances[probeCount]);float TAt(float distance){int low=0,high=probeCount;while(low+1<high){int m=(low+high)/2;if(distances[m]<distance)low=m;else high=m;}return (low+Mathf.InverseLerp(distances[low],distances[high],distance))/probeCount;}
            int sampleCount=Mathf.Clamp(Mathf.CeilToInt(length/.32f),2,1400);for(int i=0;i<=sampleCount;i++)samples.Add(PathAnchorResolver.EvaluatePoints(points,TAt(length*i/sampleCount)));
            var shades=plankShades;int woodCount=shades.Length;var vertices=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>[woodCount+1];for(int k=0;k<tris.Length;k++)tris[k]=new List<int>();var random=new System.Random(104);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int slot){int n=vertices.Count;vertices.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right});tris[slot].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
            void Box(Vector3 center,Vector3 half,int slot){var a=center-half;var b=center+half;Quad(new Vector3(a.x,b.y,a.z),new Vector3(a.x,b.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(b.x,b.y,a.z),slot);Quad(new Vector3(a.x,a.y,a.z),new Vector3(a.x,b.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,a.y,a.z),slot);Quad(new Vector3(b.x,a.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,a.y,b.z),slot);Quad(new Vector3(a.x,a.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,b.y,a.z),new Vector3(a.x,a.y,a.z),slot);Quad(new Vector3(b.x,a.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,b.y,b.z),new Vector3(b.x,a.y,b.z),slot);}
            var left=new List<Vector3>();var right=new List<Vector3>();
            for(int i=0;i<samples.Count;i++){var tangent=samples[Mathf.Min(i+1,samples.Count-1)]-samples[Mathf.Max(0,i-1)];tangent.y=0;if(tangent.sqrMagnitude<.0001f)tangent=Vector3.forward;var side=Vector3.Cross(Vector3.up,tangent.normalized)*node.width*.5f;left.Add(samples[i]-side+Vector3.up*DeckHeight);right.Add(samples[i]+side+Vector3.up*DeckHeight);}
            for(int i=0;i<samples.Count-1;i++){var l=left[i];var r=right[i];var nl=left[i+1];var nr=right[i+1];Quad(l+Vector3.down*.012f,nl+Vector3.down*.012f,nr+Vector3.down*.012f,r+Vector3.down*.012f,0);float inset=.012f;var a=Vector3.Lerp(l,nl,i==0?0:inset);var b=Vector3.Lerp(nl,l,inset);var c=Vector3.Lerp(nr,r,inset);var d=Vector3.Lerp(r,nr,i==0?0:inset);int shade=random.Next(woodCount);Quad(a,b,c,d,shade);Quad(a+Vector3.down*.04f,a,d,d+Vector3.down*.04f,shade);Quad(b,b+Vector3.down*.04f,c+Vector3.down*.04f,c,shade);Quad(l+Vector3.down*.24f,nl+Vector3.down*.24f,nl,l,0);Quad(r,nr,nr+Vector3.down*.24f,r+Vector3.down*.24f,0);}
            if(firstTarget!=null&&firstTarget.anchor=="edge"&&samples.Count>1&&document?.Find(firstTarget.targetId) is BoardwalkNode parent)
            {
                int segment=parent.points.FindIndex(p=>p.id==firstTarget.pointId);var direction=samples[1]-samples[0];direction.y=0;
                if(segment>=0&&direction.sqrMagnitude>.0001f)
                {
                    direction.Normalize();var worldForward=Quaternion.Euler(0,node.transform.yaw,0)*direction;var outward=resolver.At(parent,segment,firstTarget.t,firstTarget.side).direction;
                    var worldSide=Vector3.Cross(Vector3.up,worldForward);float crossing=Vector3.Dot(worldForward,outward);
                    float overlap=crossing>.001f?Mathf.Min(10,(node.width*node.transform.scale*.5f*Mathf.Abs(Vector3.Dot(worldSide,outward))+.15f)/Mathf.Max(.08f,crossing))/node.transform.scale:.6f;
                    var extension=-direction*overlap;Quad(left[0]+extension,left[0],right[0],right[0]+extension,0);
                }
            }
            var arc=new BoardwalkArcTable(points);var openings=new List<BoardwalkRailingLayout.Opening>();
            if(document!=null)foreach(var candidate in document.nodes)if(candidate is BoardwalkNode child)foreach(var point in child.points)
            {
                var target=point.target;if(target==null||target.anchor!="edge"||target.targetId!=node.id)continue;
                int segment=node.points.FindIndex(p=>p.id==target.pointId);if(segment<0||segment+1>=node.points.Count||node.points[segment+1].id!=target.endPointId)continue;
                float t=(segment+target.t)/(node.points.Count-1);float center=arc.Distance(t);float half=child.width*child.transform.scale/node.transform.scale*.5f;var childPoints=resolver.LocalPoints(child);int endpoint=child.points.IndexOf(point);if(childPoints.Count>1&&(endpoint==0||endpoint==childPoints.Count-1)){var direction=endpoint==0?childPoints[1]-childPoints[0]:childPoints[childPoints.Count-2]-childPoints[childPoints.Count-1];direction.y=0;var worldDirection=Quaternion.Euler(0,child.transform.yaw,0)*direction.normalized;var normal=resolver.At(node,segment,target.t,target.side).direction;float crossing=Mathf.Abs(Vector3.Dot(worldDirection,normal));half=Mathf.Min(10/node.transform.scale,half/Mathf.Max(.1f,crossing));}
                openings.Add(new BoardwalkRailingLayout.Opening{start=center-half,end=center+half,side=target.side});
            }
            float spacing=postSpacing/Mathf.Max(.001f,node.transform.scale),minDistance=junctionMinDistance/Mathf.Max(.001f,node.transform.scale);
            Vector3 Edge(float distance,int side)
            {
                float t=arc.Parameter(distance);var center=PathAnchorResolver.EvaluatePoints(points,t);
                var tangent=PathAnchorResolver.EvaluatePoints(points,Mathf.Min(1,t+.001f))-PathAnchorResolver.EvaluatePoints(points,Mathf.Max(0,t-.001f));tangent.y=0;if(tangent.sqrMagnitude<.000001f)tangent=Vector3.forward;
                return center+Vector3.Cross(Vector3.up,tangent.normalized)*(node.width*.5f*side)+Vector3.up*.27f;
            }
            void Rope(Vector3 a,Vector3 b)
            {
                var h=Vector3.Cross(Vector3.up,b-a).normalized;if(h.sqrMagnitude<.001f)return;
                for(int ring=0;ring<6;ring++){float t0=ring/6f,t1=(ring+1)/6f;var c0=Vector3.Lerp(a,b,t0)+Vector3.up*(.69f-.64f*t0*(1-t0));var c1=Vector3.Lerp(a,b,t1)+Vector3.up*(.69f-.64f*t1*(1-t1));for(int j=0;j<6;j++){float u=j*Mathf.PI/3,v=(j+1)*Mathf.PI/3;var r0=(h*Mathf.Cos(u)+Vector3.up*Mathf.Sin(u))*.025f;var r1=(h*Mathf.Cos(v)+Vector3.up*Mathf.Sin(v))*.025f;Quad(c0+r0,c1+r0,c1+r1,c0+r1,woodCount);}}
            }
            var junctionCorners=new List<Vector3>();
            if(firstTarget!=null&&firstTarget.anchor=="edge"&&document?.Find(firstTarget.targetId) is BoardwalkNode main)
            {
                int segment=main.points.FindIndex(p=>p.id==firstTarget.pointId);
                if(segment>=0&&segment+1<main.points.Count&&main.points[segment+1].id==firstTarget.endPointId)
                {
                    var parentPoints=resolver.LocalPoints(main);var parentArc=new BoardwalkArcTable(parentPoints);
                    float t=(segment+firstTarget.t)/(main.points.Count-1),center=parentArc.Distance(t);
                    var direction=points[1]-points[0];direction.y=0;
                    var worldDirection=Quaternion.Euler(0,node.transform.yaw,0)*direction.normalized;
                    var normal=resolver.At(main,segment,firstTarget.t,firstTarget.side).direction;
                    float crossing=Mathf.Abs(Vector3.Dot(worldDirection,normal));
                    float half=Mathf.Min(10/main.transform.scale,node.width*node.transform.scale/main.transform.scale*.5f/Mathf.Max(.1f,crossing));
                    foreach(float distance in new[]{center-half,center+half})
                    {
                        if(distance<0||distance>parentArc.Length)continue;
                        float pt=parentArc.Parameter(distance);var pc=PathAnchorResolver.EvaluatePoints(parentPoints,pt);
                        var tangent=PathAnchorResolver.EvaluatePoints(parentPoints,Mathf.Min(1,pt+.001f))-PathAnchorResolver.EvaluatePoints(parentPoints,Mathf.Max(0,pt-.001f));tangent.y=0;if(tangent.sqrMagnitude<.000001f)tangent=Vector3.forward;
                        var local=pc+Vector3.Cross(Vector3.up,tangent.normalized)*(main.width*.5f*firstTarget.side)+Vector3.up*.27f;
                        var world=main.transform.position+Quaternion.Euler(0,main.transform.yaw,0)*(local*main.transform.scale);
                        junctionCorners.Add(transform.InverseTransformPoint(world));
                    }
                }
            }
            for(int side=-1;side<=1;side+=2)
            {
                var posts=BoardwalkRailingLayout.Build(arc.Length,spacing,minDistance,side,openings,firstTarget!=null);
                if(posts.Count>0&&junctionCorners.Count>0)
                {
                    var start=Edge(posts[0].distance,side);int nearest=0;
                    for(int i=1;i<junctionCorners.Count;i++)if((junctionCorners[i]-start).sqrMagnitude<(junctionCorners[nearest]-start).sqrMagnitude)nearest=i;
                    Rope(junctionCorners[nearest],start);junctionCorners.RemoveAt(nearest);
                }
                for(int i=0;i<posts.Count;i++)
                {
                    var p=Edge(posts[i].distance,side);Box(p+Vector3.up*.4f,new Vector3(.07f,.4f,.07f),0);
                    if(i%2==0||posts[i].corner)Box(p-Vector3.up*1.8f,new Vector3(.1f,1.8f,.1f),0);
                    if(i>0&&!BoardwalkRailingLayout.CrossesOpening(posts[i-1].distance,posts[i].distance,side,openings))Rope(Edge(posts[i-1].distance,side),p);
                }
            }
            if(mesh)Destroy(mesh);mesh=new Mesh{name="Boardwalk geometry"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.subMeshCount=tris.Length;for(int k=0;k<tris.Length;k++)mesh.SetTriangles(tris[k],k);mesh.RecalculateNormals();mesh.RecalculateBounds();GetComponent<MeshFilter>().sharedMesh=mesh;var materials=new Material[woodCount+1];for(int k=0;k<woodCount;k++)materials[k]=shades[k];materials[woodCount]=ropeMaterial;GetComponent<MeshRenderer>().sharedMaterials=materials;var hit=GetComponent<MeshCollider>();hit.sharedMesh=null;hit.sharedMesh=mesh;
        }
        void OnDestroy(){if(mesh)Destroy(mesh);}
    }
    // Derived presentation data: distances are local arc lengths, never layout nodes.
    internal static class BoardwalkRailingLayout
    {
        public struct Opening { public float start,end; public int side; }
        public struct Post { public float distance; public bool corner; }
        public static List<Post> Build(float length,float spacing,float minDistance,int side,List<Opening> openings,bool skipStart)
        {
            var corners=new List<Post>();
            foreach(var gap in openings)if(gap.side==side)
            {
                if(gap.start>=0&&gap.start<=length)corners.Add(new Post{distance=gap.start,corner=true});
                if(gap.end>=0&&gap.end<=length)corners.Add(new Post{distance=gap.end,corner=true});
            }
            corners.Sort((a,b)=>a.distance.CompareTo(b.distance));
            for(int i=corners.Count-1;i>=0;i--)
            {
                bool inside=false;foreach(var gap in openings)if(gap.side==side&&corners[i].distance>gap.start+.001f&&corners[i].distance<gap.end-.001f){inside=true;break;}
                if(inside||(i>0&&Mathf.Abs(corners[i].distance-corners[i-1].distance)<.001f))corners.RemoveAt(i);
            }
            var posts=new List<Post>(corners);spacing=Mathf.Max(.1f,spacing);minDistance=Mathf.Max(0,minDistance);
            int count=Mathf.Min(4000,Mathf.FloorToInt(length/spacing));
            for(int i=skipStart?1:0;i<=count;i++)
            {
                float distance=i*spacing;if(distance>length+.0001f)continue;
                bool blocked=false;foreach(var gap in openings)if(gap.side==side&&distance>gap.start&&distance<gap.end){blocked=true;break;}
                if(blocked)continue;foreach(var corner in corners)if(Mathf.Abs(distance-corner.distance)<minDistance){blocked=true;break;}
                if(!blocked)posts.Add(new Post{distance=distance});
            }
            posts.Sort((a,b)=>a.distance.CompareTo(b.distance));return posts;
        }
        public static bool CrossesOpening(float from,float to,int side,List<Opening> openings)
        {
            foreach(var gap in openings)if(gap.side==side&&from<gap.end-.001f&&to>gap.start+.001f)return true;
            return false;
        }
    }

}
