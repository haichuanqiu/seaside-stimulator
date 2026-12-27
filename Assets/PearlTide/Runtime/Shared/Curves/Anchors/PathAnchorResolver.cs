using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace PearlTide.Presentation
{
    // Resolves references for presentation; it never modifies the saved points.
    public sealed class PathAnchorResolver
    {
        public struct Anchor {public Vector3 position,direction;public string startId,endId;public float t;public int side;}
        readonly BuildingDocument document;readonly Func<string,string,Transform> sockets;
        readonly Func<string, BuildingDefinition> definition;
        readonly Dictionary<(string,string),Transform> prefabSockets = new();

        // During a layout edit both snapshots share the same scene objects. Resolve the
        // socket in its prefab frame, then apply the entrance pose from this snapshot.
        internal SnapCurveEdge ResolveStairAnchor(StairEdgeAnchor anchor)
        {
            if (anchor == null || document.Find(anchor.hostId) is not BuildingNode host) return null;
            var type = definition(host.AssetId);
            if (!type || !type.edgeProvider) return null;
            return type.edgeProvider.AttachmentEdges(document, host, type, this).FirstOrDefault(edge => edge.Key == anchor.edgeKey);
        }

        internal Vector3[] StairControls(BezierStairNode stair)
        {
            var points = stair.path.GetControlPoints();
            if (stair.startAnchor == null && stair.endAnchor == null) { BezierStairNode.SimplifyControls(points,stair.path,true,true); return points; }
            var pose = stair.transform;
            var local = Matrix4x4.TRS(pose.position, Quaternion.Euler(0, pose.yaw, 0), Vector3.one * pose.scale).inverse;
            void ResolveEnd(int end, int handle, StairEdgeAnchor anchor)
            {
                var edge = ResolveStairAnchor(anchor);
                if (edge == null) return;
                var point = local.MultiplyPoint3x4(edge.WorldPoint(anchor.t)) + Vector3.up * anchor.heightOffset;
                points[handle] += point - points[end];
                points[end] = point;
                float d=.001f/Mathf.Max(1,edge.SpanCount);
                var tangent=local.MultiplyVector(edge.WorldPoint(Mathf.Min(1,anchor.t+d))-edge.WorldPoint(Mathf.Max(0,anchor.t-d)));
                var normal=Vector3.Cross(Vector3.up,tangent).normalized;
                var offset=points[handle]-point;
                if(normal.sqrMagnitude>.001f)
                {
                    if(Vector3.Dot(normal,offset)<0)normal=-normal;
                    points[handle]=point+normal*Vector3.ProjectOnPlane(offset,Vector3.up).magnitude;
                }
            }
            ResolveEnd(0, 1, stair.startAnchor);
            ResolveEnd(points.Length - 1, points.Length - 2, stair.endAnchor);
            if(stair.startAnchor?.hostId is string hostId && stair.endAnchor?.hostId==hostId &&
                stair.startAnchor.edgeKey!=stair.endAnchor.edgeKey &&
                definition(document.Find(hostId)?.AssetId)?.edgeProvider is PassageLandings &&
                stair.path.Points.Count==2)
            {
                for(int i=1;i<points.Length-1;i++)
                    points[i]=Vector3.Lerp(points[0],points[points.Length-1],(float)i/(points.Length-1));
            }
            BezierStairNode.SimplifyControls(points,stair.path,true,true);
            return points;
        }

        Transform PrefabSocket(ItemNode item,string id)
        {
            var key=(item.itemId,id);
            if(!prefabSockets.TryGetValue(key,out var socket))
            {
                var prefab=(definition(item.itemId) as BuildingItemDefinition)?.prefab;
                socket=prefab ? prefab.GetComponentsInChildren<IslandAnchorSocket>(true)
                    .SingleOrDefault(s=>s.anchorId==id)?.transform : null;
                prefabSockets[key]=socket;
            }
            return socket;
        }

        internal Vector3 SocketPoint(PathAnchorReference target)
        {
            if(document.Find(target.targetId) is ItemNode item && PrefabSocket(item,target.pointId) is Transform socket)
            {
                var prefab=((BuildingItemDefinition)definition(item.itemId)).prefab.transform;
                var point=prefab.InverseTransformPoint(socket.TransformPoint(target.offset));
                var scale=item.dimensions*item.transform.scale;
                var frame=socket.GetComponentInParent<PassageLandingFrame>();
                var local=frame ? frame.ScaledSocketPoint(point,scale,prefab) : Vector3.Scale(point,scale);
                return item.transform.position+Quaternion.Euler(0,item.transform.yaw,0)*local;
            }
            var live=sockets?.Invoke(target.targetId,target.pointId);
            if(live)return live.TransformPoint(target.offset);
            throw new InvalidOperationException("Missing path socket: "+target.pointId);
        }

        internal Vector3 SocketForward(PathAnchorReference target)
        {
            if(document.Find(target.targetId) is ItemNode item && PrefabSocket(item,target.pointId) is Transform socket)
            {
                var prefab=((BuildingItemDefinition)definition(item.itemId)).prefab.transform;
                return Vector3.ProjectOnPlane(Quaternion.Euler(0,item.transform.yaw,0) *
                    prefab.InverseTransformDirection(socket.forward),Vector3.up);
            }
            var live=sockets?.Invoke(target.targetId,target.pointId);
            return live ? Vector3.ProjectOnPlane(live.forward,Vector3.up) : Vector3.zero;
        }

        // Read the authored cubic before applying any socket direction. Both ends point into the path.
        internal static Vector3 EndpointApproach(BoardwalkNode path,IReadOnlyList<Vector3> positions,int end)
        {
            int adjacent=end==0 ? 1 : end-1;
            var chord=positions[adjacent]-positions[end];
            var handle=path.points[end].HandleToward(chord,end==0);
            var rotation=Quaternion.Euler(0,path.transform.yaw,0);
            Vector3 Horizontal(Vector3 v)=>Vector3.ProjectOnPlane(rotation*v,Vector3.up);
            var direction=Horizontal(handle ?? chord/6f);
            if(direction.sqrMagnitude>1e-10f)return direction;
            // A collapsed or vertical first handle leaves the next control in charge of horizontal approach.
            int beyond=Mathf.Clamp(2*adjacent-end,0,positions.Count-1);
            var other=path.points[adjacent].HandleToward(-chord,end!=0);
            direction=Horizontal(chord+(other ?? (positions[end]-positions[beyond])/6f));
            return direction.sqrMagnitude>1e-10f ? direction : Horizontal(chord);
        }

        Vector3? EndpointHandle(BoardwalkNode path,int index,Vector3 toward,Vector3? authored)
        {
            if(path.IsRailing || (index!=0 && index!=path.points.Count-1) ||
                path.points[index].target is not {anchor:"socket"} target)return authored;
            var forward=Quaternion.Euler(0,-path.transform.yaw,0)*SocketForward(target);
            if(forward.sqrMagnitude<.00001f)return authored;
            var handle=authored ?? toward/6f;
            return forward.normalized*Vector3.ProjectOnPlane(handle,Vector3.up).magnitude+Vector3.up*handle.y;
        }
        public PathAnchorResolver(BuildingDocument document, Func<string,string,Transform> sockets,
            Func<string,BuildingDefinition> definition)
            : this(document,sockets,definition,IslandController.Instance?.world?.EnvironmentTransform) {}

        // An explicit null is a local-space preview with no terrain projection.
        public PathAnchorResolver(BuildingDocument document, Func<string,string,Transform> sockets,
            Func<string,BuildingDefinition> definition, Transform environment)
        {
            this.document = document;
            this.terrain = environment;
            this.sockets = sockets;
            this.definition = definition;
        }

        internal BuildingDefinition Definition(string id) => definition(id);
        readonly Transform terrain;
        readonly Dictionary<string,BoardwalkDefinition> paths=new();
        BoardwalkDefinition PathDefinition(BoardwalkNode node)
        {
            if(!paths.TryGetValue(node.definitionId,out var value))
                paths[node.definitionId]=value=(BoardwalkDefinition)definition(node.definitionId);
            return value;
        }
        internal bool IsFlagstone(BoardwalkNode node)=>PathDefinition(node).flagstoneMaterial!=null;
        internal bool SupportsEntrance(BoardwalkNode node)=>!node.IsRailing && PathDefinition(node) is {SupportsEntrance:true};
        internal float SurfaceHeight(BoardwalkNode node)=>PathDefinition(node).TopHeight;

        public bool FollowsSurface(BoardwalkNode node)
        {
            // Indoor paths and the two landings of a passage have an authored grade.
            if(document.Find(node.parentId) is HouseBlockNode or HouseFloorNode {index:>=0} ||
                node.points.Count>0 && node.points[0].target?.pointId is "passage-lower" or "passage-upper")return false;
            return node.curve is not OffsetBezierPath { fittedToEdge:true } and not OffsetBezierPath { keepElevation:true };
        }
        readonly Dictionary<Vector2Int,float> groundSamples = new();
        float Ground(int x,int z,Transform environment)
        {
            var key = new Vector2Int(x,z);
            if (!groundSamples.TryGetValue(key,out float height))
            {
                var origin = new Vector3(x,environment.position.y + 250f,z);
                height = GroundedPosts.TrySupport(environment.gameObject.scene.GetPhysicsScene(),origin,null,environment,out var hit)
                    ? hit.y : environment.position.y;
                groundSamples.Add(key,height);
            }
            return height;
        }

        internal Vector3 GroundSurface(BoardwalkNode path,Vector3 local,Transform environment,bool tread=true)
        {
            if (!environment) return local;
            var world = ToWorld(path,local);
            int x = Mathf.FloorToInt(world.x), z = Mathf.FloorToInt(world.z);
            var ground = Mathf.Lerp(Mathf.Lerp(Ground(x,z,environment),Ground(x+1,z,environment),world.x-x),
                Mathf.Lerp(Ground(x,z+1,environment),Ground(x+1,z+1,environment),world.x-x),world.z-z);
            var surface=local;
            surface.y=(ground-path.transform.position.y)/path.transform.scale;
            if(tread && SupportsEntrance(path))
                surface.y=Mathf.Max(local.y,surface.y);
            return surface;
        }

        // Sample the authored grade independently of terrain. Ground can only lift
        // a raised path, never pull it down to the shore.
        internal Vector3 DeckSurface(BoardwalkNode path,Vector3 local,Transform environment,
            IReadOnlyList<Vector3> knots,float t)
        {
            if(!FollowsSurface(path) || !environment)return local;
            float scaled=Mathf.Clamp01(t)*(knots.Count-1);
            int i=Mathf.Min(knots.Count-2,Mathf.FloorToInt(scaled));
            return DeckSurface(path,local,environment,knots[i],knots[i+1],i,scaled-i);
        }

        Vector3 DeckSurface(BoardwalkNode path,Vector3 local,Transform environment,
            Vector3 a,Vector3 b,int i,float u)
        {
            local.y = AuthoredGrade(path,a,b,i,u);
            return GroundSurface(path,local,environment);
        }

        internal static float AuthoredGrade(BoardwalkNode path,Vector3 a,Vector3 b,int i,float u)
        {
            // Free knots may already have been raised for the editing handles.
            // Only anchored knots need their resolved height from the host.
            float start=path.points[i].target==null?path.points[i].position.y:a.y;
            float end=path.points[i+1].target==null?path.points[i+1].position.y:b.y;
            return Mathf.Lerp(start,end,u);
        }

        Vector3 FitWorld(BoardwalkNode node, Vector3 world)
        {
            if (!FollowsSurface(node)) return world;
            var environment = terrain;
            if (!environment) return world;
            int x = Mathf.FloorToInt(world.x), z = Mathf.FloorToInt(world.z);
            if (!node.IsRailing) return ToWorld(node,GroundSurface(node,ToLocal(node,world),environment));
            float near = Mathf.Lerp(Ground(x,z,environment),Ground(x+1,z,environment),world.x-x);
            float far = Mathf.Lerp(Ground(x,z+1,environment),Ground(x+1,z+1,environment),world.x-x);
            world.y = Mathf.Max(world.y,Mathf.Lerp(near,far,world.z-z));
            return world;
        }

        float DeckBase(BoardwalkNode node) => WalkWater.DeckLevel-SurfaceHeight(node)*node.transform.scale;

        internal Vector3 ProjectEndpoint(BoardwalkNode node, Ray ray, Vector3 fallback, float grade = float.NegativeInfinity)
        {
            if (!terrain || !FollowsSurface(node)) return fallback;

            // Cast through the changing preview. Below the deck, use one fixed plane
            // across both sea and shallow sand so an oblique ray cannot jump in depth.
            float reach = 2000f;
            bool raised = SupportsEntrance(node);
            if (raised)
            {
                grade = Mathf.Max(grade,DeckBase(node));
                fallback.y = grade;
                var plane = new Plane(Vector3.up, -grade);
                if (plane.Raycast(ray, out float distance) && distance < reach)
                {
                    reach = distance;
                    fallback = ray.GetPoint(distance);
                }
                if (WalkWater.TryPlacementPoint(ray, reach, out var water, out float waterDistance))
                {
                    reach = waterDistance;
                    fallback = water;
                }
            }
            if (!GroundedPosts.TrySupport(terrain.gameObject.scene.GetPhysicsScene(), ray, reach,
                null, terrain, out var ground, minUp: .2f)) return fallback;

            // Use the slope to aim in XZ. Terrain lift belongs to the evaluated surface only.
            if (raised) ground.y = grade;
            return ground;
        }

        internal Vector3 PlaceOnIsland(BoardwalkNode node,Vector3 position)
        {
            var environment = terrain;
            if (!FollowsSurface(node) || !environment) return position;
            // Saving the resolved ground height here turns the entire span into a ramp.
            // LocalPoints and DeckSurface already lift each sample after grid snapping.
            if (SupportsEntrance(node))
            {
                position.y = Mathf.Max(position.y,DeckBase(node));
                return position;
            }
            position.y = environment.position.y;
            return FitWorld(node,position);
        }

        public Vector3 SurfacePoint(BoardwalkNode node,IReadOnlyList<Vector3> points,float t,bool applyLateralOffset=true)
        {
            var local = EvaluatePoints(points,t);
            if (!node.IsRailing)return DeckSurface(node,local,terrain,points,t);
            bool followSurface = FollowsSurface(node);
            float scaled = Mathf.Clamp01(t)*(points.Count-1);
            int i = Mathf.Min(points.Count-2,Mathf.FloorToInt(scaled));
            float u = scaled-i;
            // Keep a bound endpoint exactly on its socket and blend onto the ground beside it.
            float weight = 1f;
            float span = Vector3.Distance(points[i],points[i+1])*node.transform.scale;
            if (node.points[i].target != null) weight = Mathf.Clamp01(span*u);
            if (node.points[i+1].target != null) weight = Mathf.Min(weight,Mathf.Clamp01(span*(1-u)));
            if (applyLateralOffset && node.lateralOffset != 0f)
            {
                var tangent = BezierPath.FlatDirection(points,t);
                local += RailOffset(node,tangent,i,u,weight);
            }
            var environment = terrain;
            if (!followSurface) return FitDeckRailing(node,local,weight,i,u);
            if (!environment || weight <= 0f) return local;
            var world = ToWorld(node,local);
            float GroundAt(Vector3 position)
            {
                position.y = environment.position.y;
                return FitWorld(node,position).y;
            }
            var left = ToWorld(node,points[i]);
            var right = ToWorld(node,points[i+1]);
            float clearance = Mathf.Lerp(left.y-GroundAt(left),right.y-GroundAt(right),u);
            world.y = Mathf.Lerp(world.y,GroundAt(world)+clearance,weight);
            return ToLocal(node,world);
        }

        // A fitted rail can cover just a slice of a deck. Its first and last
        // intervals are clipped, while the interior knots retain the host's times.
        readonly Dictionary<BoardwalkNode,List<Vector3>> railDecks=new();
        Vector3 FitDeckRailing(BoardwalkNode node,Vector3 local,float weight,int segment,float u)
        {
            if (!terrain || weight<=0 || node.curve is not OffsetBezierPath { fittedToEdge:true } fit ||
                document.Find(fit.edgeHostId) is not BoardwalkNode host || host.IsRailing || !FollowsSurface(host)) return local;
            if(!railDecks.TryGetValue(host,out var points))
            {
                railDecks[host]=null;
                railDecks[host]=points=LocalPoints(host);
            }
            if(points==null)return local;
            int spans=points.Count-1;
            float first=fit.edgeFrom*spans;
            float interval=Mathf.Floor(first+.00001f)+segment;
            float t=Mathf.Lerp(Mathf.Max(first,interval),Mathf.Min(fit.edgeTo*spans,interval+1),u)/spans;
            var surface=DeckSurface(host,ToLocal(host,ToWorld(node,local)),terrain,points,t);
            var top=ToWorld(host,surface+Vector3.up*SurfaceHeight(host));
            local.y=Mathf.Lerp(local.y,ToLocal(node,top).y,weight);
            return local;
        }

        Vector3 RailOffset(BoardwalkNode rail,Vector3 tangent,int segment,float t,float weight)
        {
            var offset = LateralOffset(rail,tangent)*weight;
            if (weight >= 1f || rail.curve is not OffsetBezierPath { fittedToEdge:true }) return offset;
            int near = t <= .5f ? segment : segment+1;
            if (rail.points[near].target == null) near = near == segment ? segment+1 : segment;
            var target = rail.points[near].target;
            if (target?.anchor != "edge" || document.Find(target.targetId) is not BoardwalkNode parent)
                return offset;
            var rotation = Quaternion.Euler(0,parent.transform.yaw-rail.transform.yaw,0);
            var knotOffset = target.offset - (parent.IsRailing ? Vector3.zero : Vector3.up*SurfaceHeight(parent));
            return offset - rotation*knotOffset*(parent.transform.scale/rail.transform.scale*(1-weight));
        }
        static Vector3 LateralOffset(BoardwalkNode node, Vector3 tangent) =>
            Vector3.Cross(Vector3.up,tangent).normalized * (node.lateralOffset / node.transform.scale);

        public List<Vector3> LocalPoints(BoardwalkNode node)
        {
            var source=node.points;
            int last=source.Count-1;
            bool socketsAtEnds=!node.IsRailing && (source[0].target?.anchor=="socket" || source[last].target?.anchor=="socket");
            bool corners=source.Exists(p=>p.corner);
            if(socketsAtEnds || corners)
            {
                source=new List<BoardwalkPointData>(source);
                source[0]=source[0].Copy();
                source[last]=source[last].Copy();
            }
            var result=new BezierPath.ResolvedKnots(source);
            var active=new HashSet<string>();
            for(int i=0;i<source.Count;i++)result.Add(ToLocal(node,ResolvePoint(node,i,active)));
            if(corners)
                for(int i=0;i<=last;i++)
                {
                    if(!source[i].corner)continue;
                    var p=source[i]=source[i].Copy();
                    if(i>0)p.incoming=p.HandleToward(result[i-1]-result[i],false);
                    if(i<last)p.outgoing=p.HandleToward(result[i+1]-result[i],true);
                }
            if(socketsAtEnds)
            {
                source[0].outgoing=EndpointHandle(node,0,result[1]-result[0],source[0].outgoing);
                source[last].incoming=EndpointHandle(node,last,result[last-1]-result[last],source[last].incoming);
            }
            return result;
        }
        static Vector3 ToWorld(BoardwalkNode n,Vector3 p)=>n.transform.position+Quaternion.Euler(0,n.transform.yaw,0)*(p*n.transform.scale);
        static Vector3 ToLocal(BoardwalkNode n,Vector3 p)=>Quaternion.Inverse(Quaternion.Euler(0,n.transform.yaw,0))*(p-n.transform.position)/n.transform.scale;
        Vector3 ResolvePoint(BoardwalkNode owner,int index,HashSet<string> active)
        {
            var point=owner.points[index];string key=owner.id+":"+point.id;if(!active.Add(key))throw new InvalidOperationException("锚点循环引用。");
            try
            {
                var target=point.target;if(target==null)return FitWorld(owner,ToWorld(owner,point.position));
                if (target.anchor == "socket") return SocketPoint(target) - Vector3.up * (SurfaceHeight(owner) * owner.transform.scale);
                var other=document.Require(target.targetId) as BoardwalkNode;if(other==null)throw new InvalidOperationException("锚点目标不是栈道。");
                int i=other.points.FindIndex(p=>p.id==target.pointId);if(i<0)throw new InvalidOperationException("目标控制点不存在。");
                Vector3 resolved;
                if(target.anchor=="point")resolved=ResolvePoint(other,i,active);
                else if(target.anchor=="edge")
                {
                    int j=other.points.FindIndex(p=>p.id==target.endPointId);if(j!=i+1)throw new InvalidOperationException("目标路径段不存在。");
                    var a=ToLocal(other,ResolvePoint(other,Mathf.Max(0,i-1),active));var b=ToLocal(other,ResolvePoint(other,i,active));var c=ToLocal(other,ResolvePoint(other,j,active));var d=ToLocal(other,ResolvePoint(other,Mathf.Min(other.points.Count-1,j+1),active));
                    var outgoing=EndpointHandle(other,i,c-b,other.points[i].HandleToward(c-b,true));
                    var incoming=EndpointHandle(other,j,b-c,other.points[j].HandleToward(b-c,false));
                    Vector3 Sample(float u) => BezierPath.EvaluateSpan(a,b,c,d,u,outgoing,incoming);
                    float t=target.t;var pointLocal=Sample(t);
                    var tangent=BezierPath.FlatDirection(c-b,outgoing??(c-a)/6f,incoming??(b-d)/6f,t);
                    float span=Vector3.Distance(b,c)*other.transform.scale;
                    float weight=Mathf.Min(other.points[i].target==null ? 1f : Mathf.Clamp01(span*t),
                        other.points[j].target==null ? 1f : Mathf.Clamp01(span*(1-t)));
                    if (other.IsRailing) pointLocal += RailOffset(other,tangent,i,t,weight);
                    if (other.IsRailing && FollowsSurface(other) && terrain is Transform environment)
                    {
                        float GroundAt(Vector3 pos) { pos.y=environment.position.y; return FitWorld(other,pos).y; }
                        var left=ToWorld(other,b); var right=ToWorld(other,c); var world=ToWorld(other,pointLocal);
                        world.y=Mathf.Lerp(world.y,GroundAt(world)+Mathf.Lerp(left.y-GroundAt(left),right.y-GroundAt(right),t),weight);
                        pointLocal=ToLocal(other,world);
                    }
                    pointLocal += Vector3.Cross(Vector3.up,tangent.normalized)*(target.side*other.width*.5f);
                    if (!other.IsRailing && FollowsSurface(other)) pointLocal = DeckSurface(other,pointLocal,terrain,b,c,i,t);
                    else if (other.IsRailing) pointLocal = FitDeckRailing(other,pointLocal,weight,i,t);
                    resolved=ToWorld(other,pointLocal);
                }
                else throw new InvalidOperationException("未知锚点类型："+target.anchor);
                return resolved+Quaternion.Euler(0,other.transform.yaw,0)*(target.offset*other.transform.scale);
            }
            finally{active.Remove(key);}
        }
        public Vector3 Evaluate(BoardwalkNode node,float t)
        {
            return SurfacePoint(node,LocalPoints(node),t);
        }
        public static Vector3 EvaluatePoints(IReadOnlyList<Vector3> points,float t) => BezierPath.Evaluate(points,t);
        internal Vector3 DeckEdge(BoardwalkNode node,IReadOnlyList<Vector3> points,float t,Vector3 offset)
        {
            var edge=EvaluatePoints(points,t)+offset;
            return DeckSurface(node,edge,terrain,points,t);
        }

        public Anchor At(BoardwalkNode node,int segment,float t,int side)
            => At(node, LocalPoints(node), segment, t, side);

        internal Anchor At(BoardwalkNode node, IReadOnlyList<Vector3> points, int segment, float t, int side)
        {
            float global=(segment+Mathf.Clamp01(t))/(points.Count-1);
            var tangent=BezierPath.FlatDirection(points,global);
            var outward=Vector3.Cross(Vector3.up,tangent.normalized)*side;
            var rotation=Quaternion.Euler(0,node.transform.yaw,0);
            var offset=outward*node.width*.5f;
            var edge=node.IsRailing?SurfacePoint(node,points,global)+offset:DeckEdge(node,points,global,offset);
            return new Anchor{startId=node.points[segment].id,endId=node.points[segment+1].id,t=t,side=side,position=ToWorld(node,edge),direction=rotation*outward};
        }

        readonly Dictionary<(string,int), (Vector3 start,Vector3 end)> cornerOffsets = new();
        internal Anchor PlacementEdge(BoardwalkNode node,IReadOnlyList<Vector3> points,int segment,float t,int side)
        {
            var edge = At(node,points,segment,t,side);
            if (!cornerOffsets.TryGetValue((node.id,side),out var offsets))
            {
                Vector3 Delta(int end)
                {
                    if (!BoardwalkRailingCut.TryCorner(document,this,node,end,side,out var host,out var corner,out _))
                        return Vector3.zero;
                    var original = At(node,points,end == 0 ? 0 : points.Count-2,end,side);
                    return corner.position-original.position +
                        Vector3.up*(SurfaceHeight(host)*host.transform.scale-SurfaceHeight(node)*node.transform.scale);
                }
                offsets = (Delta(0),Delta(1));
                cornerOffsets[(node.id,side)] = offsets;
            }
            if (segment == 0) edge.position += offsets.start*(1-t);
            if (segment == points.Count-2) edge.position += offsets.end*t;
            return edge;
        }
        public bool TryPickEdge(BoardwalkNode node, Camera camera, Vector2 pointer, float radius, out Anchor anchor, bool centerline = false)
        {
            anchor = default;
            var points = LocalPoints(node);
            var deck = Vector3.up * (SurfaceHeight(node) * node.transform.scale);
            Anchor Sample(int segment,float t,int side) => At(node,points,segment,t,side);
            float best = radius * radius;
            bool found = false;
            const int samples = 24;
            for (int segment = 0; segment < points.Count - 1; segment++)
            {
                for (int side = centerline ? 0 : -1; side <= (centerline ? 0 : 1); side += 2)
                {
                    var previous = camera.WorldToScreenPoint(Sample(segment, 0f, side).position + deck);
                    for (int i = 1; i <= samples; i++)
                    {
                        var next = camera.WorldToScreenPoint(Sample(segment, i / (float)samples, side).position + deck);
                        if (CurveScreenProjection.TryNearest(previous,next,pointer,camera.orthographic,ref best,out float fraction))
                        {
                            anchor = Sample(segment, (i-1+fraction)/samples, side);
                            found = true;
                        }
                        previous = next;
                    }
                }
            }
            return found;
        }
    }
}
