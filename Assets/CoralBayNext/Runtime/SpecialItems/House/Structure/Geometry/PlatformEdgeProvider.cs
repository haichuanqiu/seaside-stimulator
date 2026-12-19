using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class PlatformEdgeProvider : CurveEdgeProvider
    {
        [SerializeField] RuntimeCutSurface deckTemplate;

        public override IEnumerable<SnapCurveEdge> Edges(BuildingDocument document,BuildingNode host,BuildingDefinition hostType,PathAnchorResolver resolver)
        {
            if (host is not ItemNode platform || !platform.Has<DeckPart>()) yield break;
            var deck=deckTemplate.transform;
            var deckToItem=platform.Has<PlatformPart>() ? deck.root.worldToLocalMatrix*deck.localToWorldMatrix :
                Matrix4x4.TRS(CurvedPool.OutlineOrigin,Quaternion.identity,CurvedPool.OutlineSize);
            Matrix4x4 Local(ItemNode p)=>Matrix4x4.Scale(p.dimensions)*deckToItem;
            Matrix4x4 World(ItemNode p)=>Matrix4x4.TRS(p.transform.position,Quaternion.Euler(0,p.transform.yaw,0),
                Vector3.one*p.transform.scale)*Local(p);
            var local=Local(platform);
            var world=World(platform);
            var shape=platform.Get<OutlinePart>()?.shape ?? PlatformOutline.Rectangle();
            var cuts=new List<List<Vector2>>();
            var children = document.PlatformDescendants(platform.id).ToList();
            foreach(var child in children)
            {
                var toParent=world.inverse*World(child);
                var outline=child.Get<OutlinePart>()?.shape;
                var polygon=outline==null ? PlatformOutline.Rectangle().sides.Select(s=>s[0].point) : outline.Sample();
                cuts.Add(polygon.Select(p=>{
                    var v=toParent.MultiplyPoint3x4(new Vector3(p.x,.5f,p.y));
                    return new Vector2(v.x,v.z);
                }).ToList());
            }
            if(platform.Has<PlatformPart>())
            {
                string House(string id)
                {
                    for(var n=document.Find(id);n!=null;n=document.Find(n.parentId))
                        if(n is HouseNode)return n.id;
                    return null;
                }
                var scope=House(platform.parentId);
                foreach(var pool in document.nodes.OfType<ItemNode>().Where(n=>n.Has<PoolPart>() && House(n.parentId)==scope))
                {
                    var prefab=(resolver.Definition(pool.itemId) as BuildingItemDefinition)?.prefab;
                    var volume=prefab ? prefab.GetComponent<RuntimeNegativeSpace>()?.volume : null;
                    if(!volume)continue;
                    var toDeck=world.inverse*Matrix4x4.TRS(pool.transform.position,Quaternion.Euler(0,pool.transform.yaw,0),pool.dimensions*pool.transform.scale);
                    var box=toDeck*prefab.transform.worldToLocalMatrix*volume.transform.localToWorldMatrix;
                    float center=box.MultiplyPoint3x4(volume.center).y;
                    float half=Mathf.Abs(box.MultiplyVector(Vector3.forward).y)*volume.size.z*.5f;
                    if(center+half<-.5f || center-half>.5f)continue;
                    cuts.Add(CurvedPool.DeckOpening(pool.Get<OutlinePart>()?.shape,pool.dimensions*pool.transform.scale).Select(p=>{
                        var v=toDeck.MultiplyPoint3x4(new Vector3(p.x,0,p.y));
                        return new Vector2(v.x,v.z);
                    }).ToList());
                }
            }
            for(int side=0;side<shape.sides.Length;side++) if(shape.sides[side].Count>0) yield return new Edge(platform,shape,side,local,world,cuts);
            if (children.Count == 0) yield break;
            var boundary = shape.Sample();
            for (int i = 0; i < children.Count; i++)
            {
                var child = children[i];
                var toParent = world.inverse * World(child);
                if (Mathf.Abs(toParent.MultiplyPoint3x4(Vector3.up * .5f).y - .5f) < .0001f) continue;
                var childShape = child.Get<OutlinePart>()?.shape ?? PlatformOutline.Rectangle();
                var otherCuts = cuts.Where((_, index) => index != i).ToList();
                for (int side = 0; side < childShape.sides.Length; side++)
                    if(childShape.sides[side].Count>0) yield return new Edge(platform, childShape, side, local, world, otherCuts,
                        boundary, toParent, "inset-" + child.id + "-side-" + side);
            }
        }

        sealed class Edge : SnapCurveEdge
        {
            readonly ItemNode host;
            readonly PlatformOutline outline;
            readonly int side;
            readonly Matrix4x4 local,world;
            readonly List<List<Vector2>> cuts;
            IReadOnlyList<Vector2> ranges;
            readonly List<Vector2> boundary;
            readonly Matrix4x4 toParent;
            readonly string key;
            public Edge(ItemNode host,PlatformOutline outline,int side,Matrix4x4 local,Matrix4x4 world,List<List<Vector2>> cuts,
                List<Vector2> boundary = null, Matrix4x4 toParent = default, string key = null)
            {
                this.host=host;this.outline=outline;this.side=side;this.local=local;this.world=world;this.cuts=cuts;
                this.boundary=boundary; this.toParent=toParent; this.key=key ?? "side-"+side;
            }
            public override string Key=>key;
            public override NodeTransform Frame=>host.transform;
            public override int SpanCount=>outline.sides[side].Count;
            internal override float RemapStation(SnapCurveEdge previous,float t)=>
                previous is Edge old && old.SpanCount!=SpanCount ? outline.RemapFrom(old.outline,side,t) : t;
            public override IReadOnlyList<Vector2> Ranges=>ranges ??= SnapRanges();
            IReadOnlyList<Vector2> SnapRanges()
            {
                var visible=boundary==null && cuts.Count==0 ? base.Ranges : VisibleRanges();
                var spans=outline.SnapSpans(side,0);
                if(spans.y==SpanCount)return visible;
                var result=new List<Vector2>();
                while(true)
                {
                    float start=(float)spans.x/SpanCount,end=(float)spans.y/SpanCount;
                    foreach(var range in visible)
                    {
                        var section=new Vector2(Mathf.Max(start,range.x),Mathf.Min(end,range.y));
                        if(section.y-section.x>1e-6f)result.Add(section);
                    }
                    if(spans.y==SpanCount)break;
                    spans=outline.SnapSpans(side,spans.y);
                }
                return result;
            }
            Vector2 Point(float u)
            {
                float scaled=Mathf.Clamp01(u)*SpanCount;
                int span=Mathf.Min((int)scaled,SpanCount-1);
                var point = outline.Evaluate(side,span,scaled-span);
                if (boundary == null) return point;
                var projected = toParent.MultiplyPoint3x4(Top(point));
                return new Vector2(projected.x, projected.z);
            }
            static Vector3 Top(Vector2 p)=>new Vector3(p.x,.5f,p.y);
            public override Vector3 WorldPoint(float t)=>world.MultiplyPoint3x4(Top(Point(t)));
            protected override List<BoardwalkPointData> CreateGuide()
            {
                var knots=new List<BoardwalkPointData>(SpanCount+1);
                for(int i=0;i<=SpanCount;i++)
                {
                    var k=outline.At(side,i);
                    var p=BoardwalkPointData.Free(local.MultiplyPoint3x4(Top(Point((float)i/SpanCount))));
                    p.incoming=GuideHandle(k.incoming);
                    p.outgoing=GuideHandle(k.outgoing);
                    knots.Add(p);
                }
                return knots;
            }

            Vector3 GuideHandle(Vector2 handle)
            {
                var v=new Vector3(handle.x,0,handle.y);
                if(boundary!=null)v=toParent.MultiplyVector(v);
                v.y=0;
                return local.MultiplyVector(v);
            }

            // Intersect the same sampled boundary segments used to cut the platform mesh.
            List<Vector2> VisibleRanges()
            {
                var contours = new List<List<Vector2>>(cuts);
                if (boundary != null) contours.Add(boundary);
                var stations=new List<float>{0,1};
                int count=SpanCount*PlatformOutline.Samples;
                var a=Point(0);
                for(int i=0;i<count;i++)
                {
                    var b=Point((i+1f)/count);
                    foreach(var polygon in contours)
                        for(int j=0;j<polygon.Count;j++)
                        {
                            var c=polygon[j];var d=polygon[(j+1)%polygon.Count];
                            var ab=b-a;var cd=d-c;
                            float det=Cross(ab,cd);
                            if(Mathf.Abs(det)<1e-10f)
                            {
                                if(Mathf.Abs(Cross(c-a,ab))>1e-7f || ab.sqrMagnitude<1e-12f) continue;
                                Add(Vector2.Dot(c-a,ab)/ab.sqrMagnitude);
                                Add(Vector2.Dot(d-a,ab)/ab.sqrMagnitude);
                            }
                            else
                            {
                                float v=Cross(c-a,ab)/det;
                                if(v>=0 && v<=1) Add(Cross(c-a,cd)/det);
                            }
                            void Add(float f){if(f>=0 && f<=1) stations.Add((i+f)/count);}
                        }
                    a=b;
                }
                stations.Sort();
                var result=new List<Vector2>();
                for(int i=1;i<stations.Count;i++)
                {
                    float from=stations[i-1],to=stations[i];
                    if(to-from<1e-6f) continue;
                    float mid=(from+to)*.5f;
                    var sample=Point(mid);
                    var tangent=Point(Mathf.Min(to,mid+.001f))-Point(Mathf.Max(from,mid-.001f));
                    if (boundary != null && !Inside(boundary, sample, Vector2.zero)) continue;
                    if(cuts.Any(p=>Inside(p,sample,tangent))) continue;
                    if(result.Count>0 && from-result[result.Count-1].y<1e-6f)
                        result[result.Count-1]=new Vector2(result[result.Count-1].x,to);
                    else result.Add(new Vector2(from,to));
                }
                return result;
            }
            static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            static bool Inside(List<Vector2> polygon,Vector2 point,Vector2 tangent)
            {
                bool inside=false;
                for(int i=0;i<polygon.Count;i++)
                {
                    var a=polygon[i];var b=polygon[(i+1)%polygon.Count];
                    if(Mathf.Abs(Cross(point-a,b-a))<=1e-7f && Vector2.Dot(point-a,point-b)<=0)
                        // Both contours wind counterclockwise. An exterior deck merely touching this side makes no cut.
                        return Vector2.Dot(b-a,tangent)>0;
                    if((a.y>point.y)!=(b.y>point.y) && point.x<a.x+(b.x-a.x)*(point.y-a.y)/(b.y-a.y)) inside=!inside;
                }
                return inside;
            }
        }
    }
}
