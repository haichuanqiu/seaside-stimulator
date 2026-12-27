using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace PearlTide.Presentation
{
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer),typeof(MeshCollider))]
    public sealed class BoardwalkViewCurrent:MonoBehaviour
    {
        public const float DeckHeight = .27f;
        public Material[] plankShades;
        public Material ropeMaterial;
        [Min(.1f)] public float postSpacing=1.6f;
        [Min(0)] public float junctionMinDistance=.6f;
        float PostHeight => lastDefinition && lastDefinition.solidWoodRail ? displayedPath.panelHeight-.12f : .8f;
        const float RopeHeight = .69f;
        const float PostHalfWidth = .07f;
        readonly List<(Vector3 foot, float parameter, bool shared)> railingPosts = new();

        internal bool TryPickPost(Camera camera, Vector2 pointer, float range,
            out float parameter, out Vector3 position, out float distance)
        {
            parameter = 0;
            position = default;
            distance = range;
            bool found = false;
            foreach (var post in railingPosts)
            {
                if (post.shared) continue; // The physical post is picked on its owning railing.
                var foot = transform.TransformPoint(post.foot);
                var top = transform.TransformPoint(post.foot + Vector3.up * PostHeight);
                var a = camera.WorldToScreenPoint(foot);
                var b = camera.WorldToScreenPoint(top);
                if (a.z <= 0 || b.z <= 0) continue;
                Vector2 shaft = b - a;
                float u = Mathf.Clamp01(Vector2.Dot(pointer - (Vector2)a, shaft) /
                    Mathf.Max(.0001f, shaft.sqrMagnitude));
                float pixels = Vector2.Distance(pointer, (Vector2)a + shaft * u);
                var edge = camera.WorldToScreenPoint(foot + camera.transform.right * PostHalfWidth);
                if (pixels >= distance || pixels > Mathf.Abs(edge.x - a.x) + 4f) continue;
                distance = pixels;
                parameter = post.parameter;
                position = Vector3.Lerp(foot, top, u);
                found = true;
            }
            return found;
        }

        const int RopeSegments = 8;
        Vector3 RopeCenter(Vector3 a, Vector3 b, float t) =>
            Vector3.Lerp(a, b, t) + Vector3.up * (RopeHeight - (lastDefinition && lastDefinition.rigidRail ? 0 : .64f*t*(1f-t)));

        internal bool TryPickRailingForInsert(Camera camera, Vector2 pointer, float range,
            out float parameter, out float distance)
        {
            bool found = TryPickPost(camera, pointer, range, out parameter, out _, out distance);
            for (int i = 1; i < railingPosts.Count; i++)
            {
                var a = railingPosts[i - 1];
                var b = railingPosts[i];
                var previous = camera.WorldToScreenPoint(transform.TransformPoint(RopeCenter(a.foot, b.foot, 0)));
                for (int j = 1; j <= RopeSegments; j++)
                {
                    var next = camera.WorldToScreenPoint(transform.TransformPoint(RopeCenter(a.foot, b.foot, j / (float)RopeSegments)));
                    if (previous.z > 0 && next.z > 0)
                    {
                        Vector2 line = next - previous;
                        float u = Mathf.Clamp01(Vector2.Dot(pointer - (Vector2)previous, line) / Mathf.Max(.0001f, line.sqrMagnitude));
                        float pixels = Vector2.Distance(pointer, (Vector2)previous + line * u);
                        if (pixels < distance)
                        {
                            distance = pixels;
                            float fraction = camera.orthographic ? u : u * previous.z / Mathf.Lerp(next.z, previous.z, u);
                            parameter = Mathf.Lerp(a.parameter, b.parameter, (j - 1 + fraction) / RopeSegments);
                            found = true;
                        }
                    }
                    previous = next;
                }
            }
            return found;
        }

        internal const int DeckMarginArea=5, AlternateMarginArea=6, CenterLaneArea=7;
        float walkLaneWidth;
        WalkLandmark walkMarker;
        internal void AddCenterLane(List<UnityEngine.AI.NavMeshBuildSource> sources)
        {
            var trail=walkMarker ? walkMarker.scenicTrail : null;
            if(trail==null)return;
            for(int i=1;i<trail.Length;i++)
            {
                var a=transform.TransformPoint(trail[i-1]);
                var b=transform.TransformPoint(trail[i]);
                if((b-a).sqrMagnitude<.0001f)continue;
                var frame=Matrix4x4.TRS((a+b)*.5f,Quaternion.LookRotation(b-a),Vector3.one);
                float length=(b-a).magnitude+.06f;
                // Break long edge polygons into short stretches. Otherwise the funnel can
                // wait for a distant tile boundary before crossing to the cheaper centre.
                if(((i-1)/2)%2==0)
                    sources.Add(new UnityEngine.AI.NavMeshBuildSource {
                        shape=UnityEngine.AI.NavMeshBuildSourceShape.ModifierBox,area=AlternateMarginArea,
                        transform=frame,size=new Vector3(walkLaneWidth,.45f,length)});
                sources.Add(new UnityEngine.AI.NavMeshBuildSource {
                    shape=UnityEngine.AI.NavMeshBuildSourceShape.ModifierBox,area=CenterLaneArea,
                    transform=frame,size=new Vector3(.48f,.45f,length+.12f)});
            }
        }
        Mesh mesh;string last;BuildingDocument document;PathAnchorResolver resolver;
        Matrix4x4 lastPose;
        FlagstoneMeadowMask meadowMask;
        Vector2[] stoneEdges;
        void OnEnable() { if (meadowMask) meadowMask.SetRoad(this,stoneEdges); }
        void OnDisable() { if (meadowMask) meadowMask.SetRoad(this,null); }

        Transform lastEnvironment;
        BoardwalkDefinition lastDefinition;
        LineRenderer offsetGuide;
        Material offsetGuideMaterial;
        BoardwalkNode displayedPath;

        internal void SetOffsetGuideMaterial(Material material)
        {
            offsetGuideMaterial = material;
            if (material && displayedPath != null && displayedPath.ShowOffsetGuide)
                UpdateOffsetGuide(material, displayedPath, resolver.LocalPoints(displayedPath), true);
            else if (offsetGuide)
                offsetGuide.enabled = false;
        }

        void UpdateOffsetGuide(Material material,BoardwalkNode node,List<Vector3> points,bool geometryChanged)
        {
            if(!material || !node.ShowOffsetGuide)
            {
                if(offsetGuide)offsetGuide.enabled=false;
                return;
            }
            if(offsetGuide && offsetGuide.enabled && !geometryChanged)return;
            if(!offsetGuide)
            {
                var guide=new GameObject("原始曲线");
                guide.transform.SetParent(transform,false);
                offsetGuide=guide.AddComponent<LineRenderer>();
                offsetGuide.useWorldSpace=false;
                offsetGuide.startColor=offsetGuide.endColor=new Color(1f,.84f,.40f,.85f);
                offsetGuide.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                offsetGuide.receiveShadows=false;
            }
            offsetGuide.sharedMaterial=material;
            offsetGuide.enabled=true;
            offsetGuide.startWidth=offsetGuide.endWidth=.065f/node.transform.scale;
            int steps=24*(points.Count-1);
            offsetGuide.positionCount=steps+1;
            var lift=Vector3.up*(.035f/node.transform.scale);
            for(int i=0;i<=steps;i++)
                offsetGuide.SetPosition(i,resolver.SurfacePoint(node,points,i/(float)steps,applyLateralOffset:false)+lift);
        }

        public void Sync(BoardwalkNode node,BoardwalkDefinition definition,BuildingDocument source=null,PathAnchorResolver anchorResolver=null,Transform environment=null)
        {
            if(source!=null)document=source;if(anchorResolver!=null)resolver=anchorResolver;if(resolver==null)throw new System.InvalidOperationException("Missing path anchor resolver.");
            var points=resolver.LocalPoints(node);var signature=new StringBuilder(node.width.ToString("R",CultureInfo.InvariantCulture));foreach(var p in points)signature.Append('|').Append(p.x.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(p.y.ToString("R",CultureInfo.InvariantCulture)).Append(',').Append(p.z.ToString("R",CultureInfo.InvariantCulture));
            var firstTarget=node.points[0].target;if(firstTarget!=null)
            {
                signature.Append("|linked:").Append(firstTarget.anchor).Append(':').Append(firstTarget.targetId).Append(':').Append(node.transform.yaw.ToString("R",CultureInfo.InvariantCulture)).Append(':').Append(node.transform.scale.ToString("R",CultureInfo.InvariantCulture));
                if(firstTarget.anchor=="edge"&&document?.Find(firstTarget.targetId) is BoardwalkNode targetPath){signature.Append(":").Append(targetPath.width.ToString("R",CultureInfo.InvariantCulture)).Append(":").Append(targetPath.transform.scale.ToString("R",CultureInfo.InvariantCulture));foreach(var pp in resolver.LocalPoints(targetPath))signature.Append(":").Append(pp.x.ToString("R",CultureInfo.InvariantCulture)).Append(",").Append(pp.y.ToString("R",CultureInfo.InvariantCulture)).Append(",").Append(pp.z.ToString("R",CultureInfo.InvariantCulture));int i=targetPath.points.FindIndex(p=>p.id==firstTarget.pointId);if(i>=0&&i+1<targetPath.points.Count){var direction=resolver.At(targetPath,i,firstTarget.t,firstTarget.side).direction;signature.Append(':').Append(direction.x.ToString("R",CultureInfo.InvariantCulture)).Append(':').Append(direction.z.ToString("R",CultureInfo.InvariantCulture));}}
            }
            if(document!=null)foreach(var candidate in document.nodes)if(candidate is BoardwalkNode child && !child.IsRailing)foreach(var point in child.points){var target=point.target;if(target!=null&&target.anchor=="edge"&&target.targetId==node.id)signature.Append("|opening:").Append(target.pointId).Append(':').Append(target.endPointId).Append(':').Append(target.t.ToString("R",CultureInfo.InvariantCulture)).Append(':').Append(target.side).Append(':').Append((child.width*child.transform.scale/node.transform.scale).ToString("R",CultureInfo.InvariantCulture));}
            if(document!=null)foreach(var candidate in document.nodes)if(candidate is BoardwalkNode child && !child.IsRailing)foreach(var point in child.points)if(point.target!=null&&point.target.anchor=="edge"&&point.target.targetId==node.id){signature.Append("|branch:").Append(child.transform.yaw.ToString("R",CultureInfo.InvariantCulture));foreach(var cp in resolver.LocalPoints(child))signature.Append(":").Append(cp.x.ToString("R",CultureInfo.InvariantCulture)).Append(",").Append(cp.z.ToString("R",CultureInfo.InvariantCulture));}
            // A connected post remains a span boundary when the parent curve changes.
            var junctions = new SortedSet<float>();
            bool sharedStart=false, sharedEnd=false;
            if(node.curve is OffsetBezierPath { edgeHostId: not null } fit && fit.edgeHostId==node.parentId && document!=null)
            {
                Vector3 EndPosition(BoardwalkNode rail,IReadOnlyList<Vector3> knots,float end)
                {
                    var local=resolver.SurfacePoint(rail,knots,end);
                    return rail.transform.position+Quaternion.Euler(0,rail.transform.yaw,0)*(local*rail.transform.scale);
                }
                var start=EndPosition(node,points,0);
                var end=EndPosition(node,points,1);
                foreach(var sibling in document.Children(fit.edgeHostId))
                {
                    if(sibling is not BoardwalkNode rail || rail.curve is not OffsetBezierPath neighbour ||
                        neighbour.edgeHostId!=fit.edgeHostId || string.CompareOrdinal(rail.id,node.id)>=0)continue;
                    var knots=resolver.LocalPoints(rail);
                    var a=EndPosition(rail,knots,0);
                    var b=EndPosition(rail,knots,1);
                    sharedStart|=(start-a).sqrMagnitude<.000001f || (start-b).sqrMagnitude<.000001f;
                    sharedEnd|=(end-a).sqrMagnitude<.000001f || (end-b).sqrMagnitude<.000001f;
                }
            }
            signature.Append("|corners:").Append(sharedStart).Append(sharedEnd);
            if (node.curve.BranchAttachment == BranchAttachment.ExistingPost && document != null)
            {
                foreach (var candidate in document.nodes)
                {
                    if (candidate is not BoardwalkNode child || !child.IsRailing) continue;
                    foreach (var point in child.points)
                    {
                        var target = point.target;
                        if (target?.targetId != node.id || target.anchor != "edge") continue;
                        int segment = node.points.FindIndex(p => p.id == target.pointId);
                        if (segment >= 0 && segment + 1 < node.points.Count && node.points[segment+1].id == target.endPointId)
                            junctions.Add((segment + target.t) / (node.points.Count - 1));
                    }
                }
                foreach (float t in junctions) signature.Append("|post:").Append(t.ToString("R", CultureInfo.InvariantCulture));
            }
            signature.Append("|rail:").Append(postSpacing.ToString("R",CultureInfo.InvariantCulture)).Append(":").Append(junctionMinDistance.ToString("R",CultureInfo.InvariantCulture)).Append(":").Append(node.transform.scale.ToString("R",CultureInfo.InvariantCulture));
            signature.Append("|offset:").Append(node.lateralOffset.ToString("R",CultureInfo.InvariantCulture));
            signature.Append("|surface:").Append(resolver.FollowsSurface(node));
            if (node.IsRailing && node.points[node.points.Count-1].target is PathAnchorReference endLink)
                signature.Append("|end:").Append(endLink.targetId).Append(endLink.anchor)
                    .Append((document?.Find(endLink.targetId) as BoardwalkNode)?.transform.scale);
            foreach(var knot in (points as BezierPath.ResolvedKnots)?.source ?? node.points)
            {
                signature.Append("|bound:").Append(knot.target!=null);
                if (!node.IsRailing && knot.target==null) signature.Append("|grade:").Append(knot.position.y.ToString("R",CultureInfo.InvariantCulture));
                if(knot.incoming.HasValue)signature.Append("|in:").Append(knot.id).Append(knot.incoming.Value.ToString("R",CultureInfo.InvariantCulture));
                if(knot.outgoing.HasValue)signature.Append("|out:").Append(knot.id).Append(knot.outgoing.Value.ToString("R",CultureInfo.InvariantCulture));
            }
            if(definition && definition.solidWoodRail)signature.Append("|panel:").Append(node.panelHeight.ToString("R",CultureInfo.InvariantCulture));
            string key = signature.ToString();
            var pose = transform.localToWorldMatrix;
            bool geometryChanged=key!=last || pose!=lastPose || environment!=lastEnvironment || definition!=lastDefinition;
            displayedPath = node;
            UpdateOffsetGuide(offsetGuideMaterial,node,points,geometryChanged);
            if (!geometryChanged) return;
            last = key;
            lastPose = pose;
            lastEnvironment = environment;
            lastDefinition = definition;
            var arc=new BoardwalkArcTable(points);
            if (!node.IsRailing)
            {
                if (!walkMarker && !TryGetComponent(out walkMarker)) walkMarker = gameObject.AddComponent<WalkLandmark>();
                walkMarker.landmarkTag = "boardwalk";
                walkLaneWidth=node.width*transform.lossyScale.x;
                int trailCount=Mathf.Clamp(Mathf.CeilToInt(arc.Length*transform.lossyScale.x/.75f),1,1400);
                walkMarker.scenicTrail=Enumerable.Range(0,trailCount+1).Select(i=>
                    resolver.SurfacePoint(node,points,arc.Parameter(arc.Length*i/trailCount))+Vector3.up*resolver.SurfaceHeight(node)).ToArray();
                walkMarker.localPoint = resolver.SurfacePoint(node,points, arc.Parameter(arc.Length * .5f)) + Vector3.up * resolver.SurfaceHeight(node);
            }
            if (definition && definition.flagstoneMaterial)
            {
                if (mesh) Destroy(mesh);
                mesh = FlagstonePathMesh.Build(node,points,resolver,environment,out stoneEdges,definition.steppingSlabs);
                var mask = environment ? environment.GetComponent<FlagstoneMeadowMask>() : null;
                if (environment && !mask) mask = environment.gameObject.AddComponent<FlagstoneMeadowMask>();
                if (meadowMask && meadowMask!=mask) meadowMask.SetRoad(this,null);
                meadowMask=mask;
                if (meadowMask && isActiveAndEnabled) meadowMask.SetRoad(this,stoneEdges);
                GetComponent<MeshFilter>().sharedMesh = mesh;
                GetComponent<MeshRenderer>().sharedMaterial = definition.flagstoneMaterial;
                GetComponent<MeshCollider>().sharedMesh = mesh;
                return;
            }
            var physicsScene = gameObject.scene.GetPhysicsScene();
            const int probeCount=256;var probe=new Vector3[probeCount+1];var distances=new float[probeCount+1];
            probe[0]=PathAnchorResolver.EvaluatePoints(points,0);for(int i=1;i<=probeCount;i++){probe[i]=PathAnchorResolver.EvaluatePoints(points,i/(float)probeCount);distances[i]=distances[i-1]+Vector3.Distance(probe[i-1],probe[i]);}
            float length=Mathf.Max(.01f,distances[probeCount]);float TAt(float distance){int low=0,high=probeCount;while(low+1<high){int m=(low+high)/2;if(distances[m]<distance)low=m;else high=m;}return (low+Mathf.InverseLerp(distances[low],distances[high],distance))/probeCount;}
            int seed = 104;
            foreach (char character in node.id ?? string.Empty) seed = unchecked(seed * 31 + character);
            var random = new System.Random(seed);
            float Pick(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            int sampleCount = Mathf.Clamp(Mathf.CeilToInt(length / .27f), 2, 1400);
            var shades=plankShades;int woodCount=shades.Length;var vertices=new List<Vector3>();var uv=new List<Vector3>();var tris=new List<int>[woodCount+1];for(int k=0;k<tris.Length;k++)tris[k]=new List<int>();
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int slot, float grainSeed = 0)
            {
                int n = vertices.Count;
                vertices.AddRange(new[]{a,b,c,d});
                float span = grainSeed > 0 ? Vector3.Distance(a,d) : 1;
                float breadth = grainSeed > 0 ? Vector3.Distance(a,b) : 1;
                uv.AddRange(new[]{new Vector3(0,0,grainSeed), new Vector3(0,breadth,grainSeed),
                    new Vector3(span,breadth,grainSeed), new Vector3(span,0,grainSeed)});
                tris[slot].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            void Box(Vector3 center,Vector3 half,int slot){var a=center-half;var b=center+half;Quad(new Vector3(a.x,b.y,a.z),new Vector3(a.x,b.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(b.x,b.y,a.z),slot);Quad(new Vector3(a.x,a.y,a.z),new Vector3(a.x,b.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,a.y,a.z),slot);Quad(new Vector3(b.x,a.y,b.z),new Vector3(b.x,b.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,a.y,b.z),slot);Quad(new Vector3(a.x,a.y,b.z),new Vector3(a.x,b.y,b.z),new Vector3(a.x,b.y,a.z),new Vector3(a.x,a.y,a.z),slot);Quad(new Vector3(b.x,a.y,a.z),new Vector3(b.x,b.y,a.z),new Vector3(b.x,b.y,b.z),new Vector3(b.x,a.y,b.z),slot);}
            if (!node.IsRailing)
            {
                var left=new List<Vector3>();var right=new List<Vector3>();
                for(int i=0;i<=sampleCount;i++)
                {
                    float station=i==0 || i==sampleCount?i:i+Pick(-.11f,.11f);
                    float t=TAt(length*station/sampleCount);
                    var side=Vector3.Cross(Vector3.up,BezierPath.FlatDirection(points,t).normalized)*node.width*.5f;
                    left.Add(resolver.DeckEdge(node,points,t,-side)+Vector3.up*DeckHeight);
                    right.Add(resolver.DeckEdge(node,points,t,side)+Vector3.up*DeckHeight);
                }
                // Neighbours share a skewed cut line, so their corners cannot cross on bends.
                var cutLeft = left.ToArray();
                var cutRight = right.ToArray();
                float skew = 0;
                for (int i = 1; i < sampleCount; i++)
                {
                    skew = Mathf.Lerp(skew, Pick(-.32f,.32f), .72f);
                    int step = skew >= 0 ? 1 : -1;
                    cutLeft[i] = Vector3.Lerp(left[i], left[i+step], Mathf.Abs(skew));
                    cutRight[i] = Vector3.Lerp(right[i], right[i-step], Mathf.Abs(skew));
                }
                for (int i = 0; i < sampleCount; i++)
                {
                    var l = left[i]; var r = right[i]; var nl = left[i+1]; var nr = right[i+1];
                    var side = (r-l).normalized;
                    var nextSide = (nr-nl).normalized;
                    float lateral = Pick(-.048f,.048f);
                    float leftLip = Pick(.030f,.067f) - lateral;
                    float rightLip = Pick(.030f,.067f) + lateral;
                    var leftStart = cutLeft[i] - side*leftLip;
                    var leftEnd = cutLeft[i+1] - nextSide*leftLip;
                    var rightStart = cutRight[i] + side*rightLip;
                    var rightEnd = cutRight[i+1] + nextSide*rightLip;
                    // A metric inset keeps even the narrower ends of fan-shaped boards readable.
                    float halfGap = Pick(.010f,.014f);
                    float leftInset = Mathf.Min(halfGap, Vector3.Distance(leftStart,leftEnd)*.16f);
                    float rightInset = Mathf.Min(halfGap, Vector3.Distance(rightStart,rightEnd)*.16f);
                    var a = Vector3.MoveTowards(leftStart,leftEnd,i == 0 ? 0 : leftInset);
                    var b = Vector3.MoveTowards(leftEnd,leftStart,i == sampleCount-1 ? 0 : leftInset);
                    var c = Vector3.MoveTowards(rightEnd,rightStart,i == sampleCount-1 ? 0 : rightInset);
                    var d = Vector3.MoveTowards(rightStart,rightEnd,i == 0 ? 0 : rightInset);
                    int shade = random.Next(woodCount);
                    var drop = Vector3.down*.045f;
                    Quad(a,b,c,d,shade,Pick(1,512));
                    Quad(a+drop,a,d,d+drop,shade);
                    Quad(b,b+drop,c+drop,c,shade);
                    Quad(a+drop,b+drop,b,a,shade);
                    Quad(d,c,c+drop,d+drop,shade);
                    // A shallow timber backing keeps narrow, distant joints from flashing black.
                    var recess = Vector3.down*.009f;
                    Quad(cutLeft[i]+recess,cutLeft[i+1]+recess,cutRight[i+1]+recess,cutRight[i]+recess,shade);
                    Quad(l+Vector3.down*.24f,nl+Vector3.down*.24f,nl+drop,l+drop,0);
                    Quad(r+drop,nr+drop,nr+Vector3.down*.24f,r+Vector3.down*.24f,0);
                }
                if(firstTarget!=null&&firstTarget.anchor=="edge"&&document?.Find(firstTarget.targetId) is BoardwalkNode parent)
                {
                    int segment=parent.points.FindIndex(p=>p.id==firstTarget.pointId);var direction=(left[1]+right[1]-left[0]-right[0])*.5f;direction.y=0;
                    if(segment>=0&&direction.sqrMagnitude>.0001f)
                    {
                        direction.Normalize();var worldForward=Quaternion.Euler(0,node.transform.yaw,0)*direction;var outward=resolver.At(parent,segment,firstTarget.t,firstTarget.side).direction;
                        var worldSide=Vector3.Cross(Vector3.up,worldForward);float crossing=Vector3.Dot(worldForward,outward);
                        float overlap=crossing>.001f?Mathf.Min(10,(node.width*node.transform.scale*.5f*Mathf.Abs(Vector3.Dot(worldSide,outward))+.15f)/Mathf.Max(.08f,crossing))/node.transform.scale:.6f;
                        var extension=-direction*overlap;Quad(left[0]+extension,left[0],right[0],right[0]+extension,0);
                    }
                }

            }
            var openings=new List<BoardwalkRailingLayout.Opening>();
            if(document!=null)foreach(var candidate in document.nodes)if(candidate is BoardwalkNode child && !child.IsRailing)foreach(var point in child.points)
            {
                var target=point.target;if(target==null||target.anchor!="edge"||target.targetId!=node.id)continue;
                int segment=node.points.FindIndex(p=>p.id==target.pointId);if(segment<0||segment+1>=node.points.Count||node.points[segment+1].id!=target.endPointId)continue;
                float t=(segment+target.t)/(node.points.Count-1);float center=arc.Distance(t);float half=child.width*child.transform.scale/node.transform.scale*.5f;var childPoints=resolver.LocalPoints(child);int endpoint=child.points.IndexOf(point);if(childPoints.Count>1&&(endpoint==0||endpoint==childPoints.Count-1)){var direction=endpoint==0?childPoints[1]-childPoints[0]:childPoints[childPoints.Count-2]-childPoints[childPoints.Count-1];direction.y=0;var worldDirection=Quaternion.Euler(0,child.transform.yaw,0)*direction.normalized;var normal=resolver.At(node,segment,target.t,target.side).direction;float crossing=Mathf.Abs(Vector3.Dot(worldDirection,normal));half=Mathf.Min(10/node.transform.scale,half/Mathf.Max(.1f,crossing));}
                openings.Add(new BoardwalkRailingLayout.Opening{start=center-half,end=center+half,side=target.side});
            }
            float inverseScale=1f/Mathf.Max(.001f,node.transform.scale);
            float spacing=postSpacing*inverseScale,minDistance=junctionMinDistance*inverseScale;
            Vector3 Edge(float distance,int side)
            {
                float t=arc.Parameter(distance);
                var tangent=BezierPath.FlatDirection(points,t);
                var offset=Vector3.Cross(Vector3.up,tangent.normalized)*(node.width*.5f*side);
                return resolver.DeckEdge(node,points,t,offset)+Vector3.up*DeckHeight;
            }
            void Rope(Vector3 a, Vector3 b)
            {
                const int sides = 12, segments = RopeSegments;
                float radius = .025f*inverseScale;
                var span = b - a;
                var side = Vector3.Cross(Vector3.up, span).normalized;
                if (side.sqrMagnitude < .001f) return;
                if(definition && definition.rigidRail)
                {
                    var lateral=side*(.038f*inverseScale);
                    var vertical=Vector3.Cross(span,side).normalized*(.038f*inverseScale);
                    foreach(float height in new[]{RopeHeight,RopeHeight*.52f})
                    {
                        var p=a+Vector3.up*height;var q=b+Vector3.up*height;
                        Quad(p-lateral+vertical,q-lateral+vertical,q+lateral+vertical,p+lateral+vertical,0);
                        Quad(p+lateral-vertical,q+lateral-vertical,q-lateral-vertical,p-lateral-vertical,0);
                        Quad(p-lateral-vertical,q-lateral-vertical,q-lateral+vertical,p-lateral+vertical,0);
                        Quad(p+lateral+vertical,q+lateral+vertical,q+lateral-vertical,p+lateral-vertical,0);
                    }
                    return;
                }
                int first = vertices.Count;
                var indices = tris[woodCount];
                for (int ring = 0; ring <= segments; ring++)
                {
                    float t = ring / (float)segments;
                    var center = RopeCenter(a, b, t);
                    var tangent = span + Vector3.up * (.64f*(2*t-1));
                    var up = Vector3.Cross(tangent, side).normalized;
                    for (int j = 0; j < sides; j++)
                    {
                        float angle = j * (2*Mathf.PI/sides);
                        vertices.Add(center + radius*(side*Mathf.Cos(angle) + up*Mathf.Sin(angle)));
                        uv.Add(new Vector3(t, j/(float)sides, 0));
                        if (ring == 0) continue;
                        int prev = first + (ring-1)*sides + j;
                        int next = first + (ring-1)*sides + (j+1)%sides;
                        indices.Add(prev); indices.Add(next); indices.Add(prev+sides);
                        indices.Add(next); indices.Add(next+sides); indices.Add(prev+sides);
                    }
                }
            }
            if (node.IsRailing)
            {
                railingPosts.Clear();
                void AddPost(float t, BoardwalkNode sharedPostOwner = null)
                {
                    var foot = resolver.SurfacePoint(node, points, t);
                    if (sharedPostOwner != null)
                    {
                        // RopeCenter adds the local tie height. Match the existing post's world-space tie.
                        foot += Vector3.up * RopeHeight * (sharedPostOwner.transform.scale / node.transform.scale - 1f);
                    }
                    else if(!(t==0 && sharedStart || t==1 && sharedEnd))
                        Box(foot + Vector3.up * (PostHeight * .5f),
                            new Vector3(PostHalfWidth*inverseScale, PostHeight * .5f, PostHalfWidth*inverseScale), 0);
                    if (railingPosts.Count > 0)
                    {
                        var previous=railingPosts[railingPosts.Count-1];
                        if (definition && definition.solidWoodRail)
                        {
                            int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(previous.foot,foot)/.11f));
                            var a=previous.foot;
                            for(int i=1;i<=count;i++)
                            {
                                float u=Mathf.Lerp(previous.parameter,t,(float)i/count);
                                var b=i==count?foot:resolver.SurfacePoint(node,points,u);
                                var edge=Vector3.Cross(b-a,Vector3.up).normalized*(.045f*inverseScale);
                                var top=Vector3.up*node.panelHeight;
                                int shade=(i*13+railingPosts.Count)%woodCount;
                                Quad(a-edge,a-edge+top,b-edge+top,b-edge,shade);
                                Quad(b+edge,b+edge+top,a+edge+top,a+edge,shade);
                                Quad(a-edge+top,a+edge+top,b+edge+top,b-edge+top,shade);
                                Quad(a+edge,a+edge+top,a-edge+top,a-edge,shade);
                                Quad(b-edge,b-edge+top,b+edge+top,b+edge,shade);
                                Quad(a-edge,b-edge,b+edge,a+edge,shade);
                                a=b;
                            }
                        }
                        else Rope(previous.foot,foot);
                    }
                    railingPosts.Add((foot, t, sharedPostOwner != null || t==0 && sharedStart || t==1 && sharedEnd));
                }
                var endTarget = node.points[node.points.Count-1].target;
                var endParent = endTarget?.anchor == "edge" ? document?.Find(endTarget.targetId) as BoardwalkNode : null;
                var parentRailing = firstTarget?.anchor == "edge" ? document?.Find(firstTarget.targetId) as BoardwalkNode : null;
                AddPost(0f, parentRailing?.curve.BranchAttachment == BranchAttachment.ExistingPost ? parentRailing : null);
                junctions.Add(1f);
                float startDistance = 0f;
                foreach (float t in junctions)
                {
                    if (t <= 0f) continue;
                    float endDistance = arc.Distance(t);
                    int spans = Mathf.Max(1, Mathf.CeilToInt((endDistance - startDistance) / spacing - .00001f));
                    for (int i = 1; i < spans; i++)
                        AddPost(arc.Parameter(Mathf.Lerp(startDistance, endDistance, i / (float)spans)));
                    AddPost(t,t == 1f && endParent?.IsRailing == true ? endParent : null);
                    startDistance = endDistance;
                }
            }
            else for(int side=-1;side<=1;side+=2)
            {
                var posts=BoardwalkRailingLayout.Build(arc.Length,spacing,minDistance,side,openings,!node.IsRailing && firstTarget!=null);
                for(int i=0;i<posts.Count;i++)
                {
                    var p=Edge(posts[i].distance,side);
                    if (!node.IsRailing && (i % 2 == 0 || posts[i].corner))
                    {
                        float pileLength = 3.6f;
                        var top = transform.TransformPoint(p);
                        if (environment && GroundedPosts.TrySupport(physicsScene, top + Vector3.up * .025f,
                            transform, environment, out var ground))
                        {
                            var foot = transform.InverseTransformPoint(ground + Vector3.down * .15f);
                            pileLength = Mathf.Max(.025f, p.y - foot.y);
                        }
                        float recess = Mathf.Min(.06f,pileLength * .5f);
                        float half = (pileLength-recess) * .5f;
                        Box(p - Vector3.up * (half+recess), new Vector3(.1f*inverseScale, half, .1f*inverseScale), 0);
                    }
                }
            }
            if(mesh)Destroy(mesh);mesh=new Mesh{name="Boardwalk geometry"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;mesh.subMeshCount=tris.Length;for(int k=0;k<tris.Length;k++)mesh.SetTriangles(tris[k],k);mesh.RecalculateNormals();mesh.RecalculateBounds();GetComponent<MeshFilter>().sharedMesh=mesh;var materials=new Material[woodCount+1];for(int k=0;k<woodCount;k++)materials[k]=shades[k];materials[woodCount]=ropeMaterial;GetComponent<MeshRenderer>().sharedMaterials=materials;var hit=GetComponent<MeshCollider>();hit.sharedMesh=null;hit.sharedMesh=mesh;
        }
        // The full deck includes individual planks, posts, ropes and a cooked collider.
        // While a connected house moves, only the deck footprint needs to follow the socket.
        Mesh movePreview;
        Vector3[] moveVertices, moveNormals;
        Vector2[] moveUv;
        MeshFilter moveFilter;
        public void PreviewMove(BoardwalkNode path, BuildingDocument preview, PathAnchorResolver anchors)
        {
            if (path.IsRailing || (lastDefinition && lastDefinition.flagstoneMaterial))
            {
                Sync(path,lastDefinition,preview,anchors,lastEnvironment);
                return;
            }
            var points = anchors.LocalPoints(path);
            int steps = Mathf.Clamp((points.Count - 1) * 12, 12, 192);
            if (!movePreview || moveVertices.Length != 2 * (steps + 1))
            {
                if (movePreview) Destroy(movePreview);
                movePreview = new Mesh { name = "Boardwalk drag preview" };
                movePreview.MarkDynamic();
                moveVertices = new Vector3[2 * (steps + 1)];
                moveNormals = new Vector3[moveVertices.Length];
                moveUv = new Vector2[moveVertices.Length];
                var indices = new int[steps * 6];
                for (int i = 0; i <= steps; i++)
                {
                    int v = i * 2;
                    moveNormals[v] = moveNormals[v + 1] = Vector3.up;
                    if (i == steps) break;
                    int t = i * 6;
                    indices[t] = v; indices[t+1] = v+2; indices[t+2] = v+1;
                    indices[t+3] = v+1; indices[t+4] = v+2; indices[t+5] = v+3;
                }
                movePreview.vertices = moveVertices;
                movePreview.normals = moveNormals;
                movePreview.subMeshCount = plankShades.Length + 1;
                movePreview.SetTriangles(indices, 0);
                moveFilter = GetComponent<MeshFilter>();
            }
            float length = 0;
            var previous = points[0];
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                var p = anchors.SurfacePoint(path,points, t);
                var next = PathAnchorResolver.EvaluatePoints(points, Mathf.Min(1, t + 1f/steps));
                var side = Vector3.Cross(Vector3.up, next - previous).normalized * (.5f * path.width);
                length += Vector3.Distance(p, previous);
                int v = i * 2;
                moveVertices[v] = anchors.DeckEdge(path,points,t,-side)+Vector3.up*anchors.SurfaceHeight(path);
                moveVertices[v+1] = anchors.DeckEdge(path,points,t,side)+Vector3.up*anchors.SurfaceHeight(path);
                moveUv[v] = new Vector2(0, length);
                moveUv[v+1] = new Vector2(path.width, length);
                previous = p;
            }
            movePreview.vertices = moveVertices;
            movePreview.uv = moveUv;
            movePreview.RecalculateBounds();
            if (moveFilter.sharedMesh != movePreview) moveFilter.sharedMesh = movePreview;
        }
        public void EndMovePreview()
        {
            if (moveFilter && moveFilter.sharedMesh == movePreview) moveFilter.sharedMesh = mesh;
        }
        void OnDestroy(){if(mesh)Destroy(mesh);if(movePreview)Destroy(movePreview);}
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
