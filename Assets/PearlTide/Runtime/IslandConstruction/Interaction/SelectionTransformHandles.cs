using System;
using UnityEngine;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    public enum HandleScaleMode { Uniform, Volume, Wall, Footprint, Deck }
    public struct HandleTransformResult { public Vector3 position, scaleFactor; public float thickness; }
    public sealed class SelectionTransformHandles:MonoBehaviour
    {
        const int CenterHeightHandle = 14;
        CurveScreenHandles.HeightDrag centerHeight;
        const int RotationHandle = 9;
        const int FirstEdgeHandle = 10;
        static readonly int[] EdgeCorners = { 1, 2, 4, 3 };
        bool allowRotation, rotationOnly, allowResize = true;
        DeckFinishView deck;
        float initialThickness;
        int HandleCount => !allowResize ? 1 : scaleMode is HandleScaleMode.Volume or HandleScaleMode.Deck ? 9 : 5;
        bool revealOnApproach;
        readonly RotationRing rotationRing = new RotationRing();
        Quaternion startRotation;
        internal static readonly Color SnapColor=new Color32(255,168,40,255);
        internal bool SnapMatched { get; set; }
        public bool IsRotating => active == RotationHandle;
        bool IsResizingEdge => active >= FirstEdgeHandle && active < CenterHeightHandle;
        bool CanResizeEdges => allowResize && scaleMode != HandleScaleMode.Uniform;
        public static HandleScaleMode ModeFor(BuildingNode node, bool wallMounted = false)
        {
            if (wallMounted) return HandleScaleMode.Wall;
            if (node is IVolumeHandles || node?.HasPart<IVolumeHandles>() == true) return HandleScaleMode.Volume;
            if (node?.HasPart<IFootprintHandles>() == true) return HandleScaleMode.Footprint;
            return HandleScaleMode.Uniform;
        }
        bool upperEdge;
        Vector3 resizeDirection;
        Camera view;Transform target;Vector2[] screen=new Vector2[9];Bounds bounds;Quaternion axes;float wallTop;bool wallVolume;bool visible;HandleScaleMode scaleMode;bool wallsOnly;Func<Renderer,bool> boundsFilter;Func<Transform,bool> transformConstraint;
        public HandleTransformResult Result {get;private set;}int active=-1;
        Plane plane;Vector3 startHit,startPosition,startScale,fixedCorner;Bounds startBounds;Quaternion startAxes;Vector2 heightStartPointer,heightScreenAxis;float heightStartPixels;
        static Vector2 Gui(Vector2 p)=>new Vector2(p.x,Screen.height-p.y);
        public void Refresh(Camera camera,Transform selection,HandleScaleMode mode=HandleScaleMode.Uniform,bool useWallBounds=false,Func<Renderer,bool> rendererFilter=null,Func<Transform,bool> constraint=null,bool enableRotation=false,bool revealOnApproach=false,bool allowResize=true,bool rotationOnly=false)
        {
            allowRotation=enableRotation;
            this.rotationOnly=rotationOnly;
            this.allowResize=allowResize;
            // Whole houses already own a move/height handle. A rotation ring only
            // needs the root pivot, even when part of the roof is off screen.
            if(rotationOnly)
            {
                view=camera;target=selection;
                visible=enableRotation && view && target && target.gameObject.activeInHierarchy &&
                    view.WorldToScreenPoint(target.position).z>0;
                if(visible)rotationRing.Project(view,target.position);
                return;
            }
            this.revealOnApproach = revealOnApproach;
            deck=mode==HandleScaleMode.Deck && selection ? selection.GetComponentInChildren<DeckFinishView>(true) : null;
            if(mode==HandleScaleMode.Deck && (!deck || !deck.Surface))mode=HandleScaleMode.Footprint;
            scaleMode=mode;wallsOnly=useWallBounds;boundsFilter=rendererFilter;transformConstraint=constraint;view=camera;target=selection;visible=view&&target&&target.gameObject.activeInHierarchy&&BoundsFor(target,out bounds,out axes);
            if(!visible)return;
            for(int i=0;i<(scaleMode==HandleScaleMode.Volume?9:5);i++){var p=view.WorldToScreenPoint(Point(i));if(p.z<=0){visible=false;return;}screen[i]=p;}
            if(scaleMode==HandleScaleMode.Deck)
            {
                // Mid-edge grips stay separate from the footprint corners even on thin slabs.
                for(int i=0;i<4;i++)
                {
                    var mid=(Point(EdgeCorners[i])+Point(EdgeCorners[(i+1)%4]))*.5f;
                    Vector2 rim=view.WorldToScreenPoint(mid);
                    Vector2 bottom=view.WorldToScreenPoint(mid-Vector3.up*deck.Thickness*Mathf.Abs(target.lossyScale.y));
                    screen[5+i]=new Vector2(bottom.x,Mathf.Min(bottom.y,rim.y-30f));
                }
            }
            if (allowRotation)
                rotationRing.Project(view, target.position);
        }
        bool BoundsFor(Transform root,out Bounds result,out Quaternion rotation)
        {
            rotation=Quaternion.Euler(0,root.eulerAngles.y,0);var inverse=Quaternion.Inverse(rotation);result=new Bounds();bool found=false;
            wallVolume=wallsOnly || scaleMode==HandleScaleMode.Volume;
            var block=wallsOnly?root.GetComponentInChildren<HouseBlockView>(true):null;
            if(block)
            {
                var blockCenter=new Vector3(0,block.wallBase+block.wallHeight*.5f,0);
                var half=new Vector3(block.width*.5f,block.wallHeight*.5f,block.depth*.5f);
                for(int i=0;i<8;i++)
                {
                    var corner=blockCenter+Vector3.Scale(half,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    var point=inverse*block.transform.TransformPoint(corner);
                    if(!found){result=new Bounds(point,Vector3.zero);found=true;}else result.Encapsulate(point);
                }
            }
            // Fixed-width trim and moving panels do not scale about the opening's edges.
            if(scaleMode==HandleScaleMode.Wall && !root.GetComponentInChildren<BezierWindow>(true))
            {
                foreach(var cutter in root.GetComponentsInChildren<RuntimeNegativeSpace>(true))
                {
                    var box=cutter.volume;
                    if(!box || cutter.floorOpening)continue;
                    for(int i=0;i<4;i++)
                    {
                        var p=inverse*box.transform.TransformPoint(box.center+
                            Vector3.Scale(box.size,new Vector3((i&1)==0?-.5f:.5f,(i&2)==0?-.5f:.5f,0)));
                        if(!found){result=new Bounds(p,Vector3.zero);found=true;}else result.Encapsulate(p);
                    }
                }
            }
            foreach(var renderer in found?Array.Empty<Renderer>():root.GetComponentsInChildren<Renderer>(true))
            {
                if(scaleMode==HandleScaleMode.Deck && renderer!=deck.Surface)continue;
                if(boundsFilter!=null&&!boundsFilter(renderer))continue;
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;var filter=renderer.GetComponent<MeshFilter>();bool mesh=filter&&filter.sharedMesh;var box=mesh?filter.sharedMesh.bounds:renderer.bounds;
                for(int i=0;i<8;i++){var p=box.center+Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));if(mesh)p=renderer.transform.TransformPoint(p);p=inverse*p;if(!found){result=new Bounds(p,Vector3.zero);found=true;}else result.Encapsulate(p);}
            }
            if(!found)result=new Bounds(inverse*root.position,Vector3.one);
            wallTop=result.max.y;var center=result.center;var size=result.size;
            if(scaleMode==HandleScaleMode.Wall){center.z=(inverse*root.position).z;size.x=Mathf.Max(.1f,size.x);size.y=Mathf.Max(.1f,size.y);size.z=0;}
            else{center.y=scaleMode==HandleScaleMode.Deck?wallTop:wallVolume?result.min.y:root.position.y+.08f;size.x=Mathf.Max(.1f,size.x);size.z=Mathf.Max(.1f,size.z);size.y=0;}
            result.center=center;result.size=size;return true;
        }
        Vector3 Point(int i){if(i==0)return axes*bounds.center;bool top=i>=5;int c=top?i-5:i-1;if(scaleMode==HandleScaleMode.Wall)return axes*new Vector3((c&1)==0?bounds.min.x:bounds.max.x,(c&2)==0?bounds.min.y:bounds.max.y,bounds.center.z);return axes*new Vector3((c&1)==0?bounds.min.x:bounds.max.x,top?wallTop:bounds.center.y,(c&2)==0?bounds.min.z:bounds.max.z);}
        internal float NearestPointDistance(Vector2 pointer)
        {
            if(!visible || !view || !target)return float.PositiveInfinity;
            float distance=float.PositiveInfinity;
            for(int i=0;i<HandleCount;i++)
                distance=Mathf.Min(distance,Vector2.Distance(pointer,screen[i]));
            return distance;
        }
        static float SegmentDistance(Vector2 pointer, Vector2 a, Vector2 b)
        {
            var segment = b - a;
            if (segment.sqrMagnitude < 1e-8f) return Vector2.Distance(pointer, a);
            float t = Mathf.Clamp01(Vector2.Dot(pointer - a, segment) / segment.sqrMagnitude);
            return Vector2.Distance(pointer, a + segment * t);
        }

        // Both rims control the same footprint. Keep the picked elevation for ray projection.
        int Pick(Vector2 pointer, out bool upper)
        {
            upper = false;
            if(rotationOnly)return rotationRing.Hit(pointer)?RotationHandle:-1;
            int chosen = -1;
            float closest = 24f;
            for (int i = 0; i < HandleCount; i++)
            {
                float distance = Vector2.Distance(pointer, screen[i]);
                if (distance >= closest) continue;
                closest = distance;
                chosen = i;
            }
            if (closest <= 12f) return chosen;
            if (centerHeight.HitsArrow(view, Point(0), pointer)) return CenterHeightHandle;
            if (CanResizeEdges)
            {
                closest = 8f;
                for (int offset = 0; offset <= (wallVolume ? 4 : 0); offset += 4)
                for (int i = 0; i < EdgeCorners.Length; i++)
                {
                    float distance = SegmentDistance(pointer, screen[EdgeCorners[i] + offset],
                        screen[EdgeCorners[(i + 1) % 4] + offset]);
                    if (distance >= closest) continue;
                    closest = distance;
                    chosen = FirstEdgeHandle + i;
                    upper = offset != 0;
                }
                if (chosen >= FirstEdgeHandle) return chosen;
            }
            return allowRotation && rotationRing.Hit(pointer) ? RotationHandle : chosen;
        }

        Vector3 CornerDirection(int index)
        {
            int bits = index - 1;
            float second = (bits & 2) == 0 ? -1f : 1f;
            return ((bits & 1) == 0 ? Vector3.left : Vector3.right) +
                (scaleMode == HandleScaleMode.Wall ? Vector3.up : Vector3.forward) * second;
        }

        internal bool HitHandle(Vector2 pointer) => visible && view && target && Pick(pointer,out _)>=0;

        public bool Begin(Vector2 pointer)
        {
            if (!visible || !view || !target) return false;
            int chosen = Pick(pointer, out upperEdge);
            if (chosen < 0) return false;
            if (chosen == RotationHandle) rotationRing.Begin(pointer);
            else if (chosen == CenterHeightHandle) centerHeight.Begin(view, Point(0), pointer, true);
            else if (chosen >= 5 && chosen < RotationHandle)
            {
                var projected = screen[chosen] - screen[chosen - 4];
                if(scaleMode==HandleScaleMode.Deck)
                {
                    initialThickness=deck.Thickness;
                    var anchor=view.ScreenToWorldPoint(new Vector3(screen[chosen].x,screen[chosen].y,view.WorldToScreenPoint(Point(0)).z));
                    float pixels=Mathf.Abs(view.WorldToScreenPoint(anchor+Vector3.up*Mathf.Abs(target.lossyScale.y)).y-screen[chosen].y);
                    projected=Vector2.down*Mathf.Max(80f,pixels);
                }
                heightStartPixels = projected.magnitude;
                if (heightStartPixels < 4f) return false;
                heightScreenAxis = projected / heightStartPixels;
                heightStartPointer = pointer;
            }
            else
            {
                var normal = scaleMode == HandleScaleMode.Wall ? axes * Vector3.forward : Vector3.up;
                plane = new Plane(normal, Point(upperEdge ? 5 : 0));
                var ray = view.ScreenPointToRay(pointer);
                if (!plane.Raycast(ray, out float distance)) return false;
                startHit = ray.GetPoint(distance);
                if (chosen > 0)
                {
                    int edge = chosen - FirstEdgeHandle;
                    resizeDirection = edge < 0 ? CornerDirection(chosen) :
                        (CornerDirection(EdgeCorners[edge]) + CornerDirection(EdgeCorners[(edge + 1) % 4])) * .5f;
                    fixedCorner = axes * (bounds.center - Vector3.Scale(bounds.extents, resizeDirection));
                }
            }
            active = chosen;
            startPosition = target.position;
            startRotation = target.rotation;
            startScale = target.localScale;
            startBounds = bounds;
            startAxes = axes;
            Result = new HandleTransformResult { position=startPosition, scaleFactor=Vector3.one };
            return true;
        }

        public bool Drag(Vector2 pointer, bool snapRotation=false, Func<Vector3,Vector3> snapMove=null,Func<Vector3,Vector3,Vector3,Vector3> snapResize=null)
        {
            if(active<0||!target||!view)return false;
            if (IsRotating)
            {
                float deltaYaw = rotationRing.Drag(pointer, snapRotation);
                target.rotation = Quaternion.AngleAxis(deltaYaw, Vector3.up) * startRotation;
                return Quaternion.Angle(startRotation, target.rotation) > .01f;
            }var oldPosition=target.position;var oldScale=target.localScale;var oldRotation=target.rotation;var delta=Vector3.zero;if(active<5||IsResizingEdge){var ray=view.ScreenPointToRay(pointer);if(!plane.Raycast(ray,out float distance))return false;delta=ray.GetPoint(distance)-startHit;}
            if(scaleMode==HandleScaleMode.Wall && (IsResizingEdge || active>0 && active<5))
            {
                var local=Quaternion.Inverse(startAxes)*delta;
                bool resizeX = resizeDirection.x != 0;
                bool resizeY = resizeDirection.y != 0;
                float rx = ResizeFactor(0, local.x);
                float ry = ResizeFactor(1, local.y);
                var offset=Quaternion.Inverse(startAxes)*(startPosition-fixedCorner);
                float currentX=oldScale.x/startScale.x,currentY=oldScale.y/startScale.y;
                bool TryScale(float x,float y)
                {
                    var factor=new Vector3(x,y,1);var position=fixedCorner+startAxes*Vector3.Scale(offset,factor);
                    target.position=position;target.localScale=Vector3.Scale(startScale,factor);
                    if(transformConstraint==null)return true;
                    if(!transformConstraint(target))return false;
                    var adjustment=Quaternion.Inverse(startAxes)*(target.position-position);
                    // Ignore small seating corrections on the stationary side.
                    return (!resizeX || Mathf.Abs(adjustment.x)<.002f) &&
                           (!resizeY || Mathf.Abs(adjustment.y)<.002f);
                }
                float Limit(float current,float desired,bool horizontal,float other)
                {
                    bool Valid(float value)=>horizontal?TryScale(value,other):TryScale(other,value);
                    if(Valid(desired))return desired;
                    float valid=current,invalid=desired;
                    for(int i=0;i<18;i++){float mid=(valid+invalid)*.5f;if(Valid(mid))valid=mid;else invalid=mid;}
                    return valid;
                }
                if(resizeX)currentX=Limit(currentX,rx,true,currentY);
                if(resizeY)currentY=Limit(currentY,ry,false,currentX);
                if(!TryScale(currentX,currentY)){target.SetPositionAndRotation(oldPosition,oldRotation);target.localScale=oldScale;}
                Result=new HandleTransformResult{position=target.position,scaleFactor=new Vector3(target.localScale.x/startScale.x,target.localScale.y/startScale.y,target.localScale.z/startScale.z)};
                return (target.position-startPosition).sqrMagnitude>.000001f||(target.localScale-startScale).sqrMagnitude>.000001f;
            }
            if(active==CenterHeightHandle)target.position=centerHeight.Position(startPosition,pointer);
            else if(active==0){var position=startPosition+delta;target.position=snapMove!=null?snapMove(position):position;}
            else if (IsResizingEdge || active < 5) ResizeFootprint(delta, snapResize);
            else if (active >= 5)
            {
                float heightDelta = Vector2.Dot(pointer - heightStartPointer, heightScreenAxis);
                if(scaleMode==HandleScaleMode.Deck)
                {
                    float meters=Mathf.Clamp(Mathf.Round((initialThickness+heightDelta/heightStartPixels)*100f)*.01f,.08f,1.5f);
                    deck.PreviewThickness(meters);
                    Result=new HandleTransformResult{position=startPosition,scaleFactor=Vector3.one,thickness=meters};
                    return true;
                }
                float factor = Mathf.Clamp(1f + heightDelta / heightStartPixels, .2f, 4f);
                target.localScale = new Vector3(startScale.x, startScale.y * factor, startScale.z);
                // A freestanding volume can have its origin above the bottom of its geometry.
                if (!wallsOnly)
                    target.position = startPosition + Vector3.up * ((startPosition.y - startBounds.center.y) * (factor - 1f));
            }
            if(transformConstraint!=null&&!transformConstraint(target)){SnapMatched=false;target.SetPositionAndRotation(oldPosition,oldRotation);target.localScale=oldScale;}
            Result=new HandleTransformResult{position=target.position,scaleFactor=new Vector3(target.localScale.x/startScale.x,target.localScale.y/startScale.y,target.localScale.z/startScale.z)};
            return (target.position-startPosition).sqrMagnitude>.000001f||(target.localScale-startScale).sqrMagnitude>.000001f;
        }
        float ResizeFactor(int axis, float delta, float basis = 1f) =>
            Mathf.Clamp(basis + resizeDirection[axis] * delta / startBounds.size[axis], .2f, 4f);

        void ResizeFootprint(Vector3 delta, Func<Vector3,Vector3,Vector3,Vector3> snap)
        {
            var inverse = Quaternion.Inverse(startAxes);
            var local = inverse * delta;
            var offset = inverse * (startPosition - fixedCorner);
            Vector3 Position(Vector3 scale) => fixedCorner + startAxes * Vector3.Scale(offset, scale);
            var factor = new Vector3(ResizeFactor(0, local.x), 1f, ResizeFactor(2, local.z));
            if (scaleMode == HandleScaleMode.Uniform)
                factor = Vector3.one * ((factor.x + factor.z) * .5f);
            else if (snap != null)
            {
                var correction = inverse * snap(Position(factor), factor, resizeDirection);
                var before = factor;
                factor.x = ResizeFactor(0, correction.x, factor.x);
                factor.z = ResizeFactor(2, correction.z, factor.z);
                var residual = Vector3.Scale(factor - before, startBounds.size) - Vector3.Scale(correction, resizeDirection);
                if (residual.sqrMagnitude > 1e-10f) SnapMatched = false;
            }
            target.position = Position(factor);
            target.localScale = Vector3.Scale(startScale, factor);
        }

        public void End(){SnapMatched=false;active=-1;}
        public void Cancel(){if(deck && active>=5 && active<RotationHandle)deck.PreviewThickness(initialThickness);SnapMatched=false;if(active>=0&&target){target.SetPositionAndRotation(startPosition,startRotation);target.localScale=startScale;}active=-1;}
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint||!target||!view)return;
            Refresh(view,target,scaleMode,wallsOnly,boundsFilter,transformConstraint,allowRotation,revealOnApproach,allowResize,rotationOnly);
            if(!visible)return;
            if(rotationOnly)
            {
                var color=GUI.color;
                var mouse=Gui(Event.current.mousePosition);
                rotationRing.Draw(mouse,rotationRing.Hit(mouse),IsRotating,target.eulerAngles.y);
                GUI.color=color;
                return;
            }
            if(active<0 || active==CenterHeightHandle)centerHeight.Draw(view,Point(0),active==CenterHeightHandle);
            var circle = CurveScreenHandles.Dot;
            var prev=GUI.color;var matrix=GUI.matrix;int[] order=EdgeCorners;
            var pointer = Event.current.mousePosition;
            bool upper = upperEdge;
            int picked = active < 0 ? Pick(Gui(pointer), out upper) : active;
            int highlightedEdge = picked - FirstEdgeHandle;
            void DrawLine(int start, int end, bool highlighted = false)
            {
                var a = Gui(screen[start]);
                var b = Gui(screen[end]);
                var delta = b - a;
                if (delta.sqrMagnitude < 1f) return;
                float distance = SegmentDistance(pointer, a, b);
                bool outerEdge = revealOnApproach && IsOuterEdge(start, end);
                float opacity = !revealOnApproach || outerEdge || highlighted ? 1f :
                    1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8f, 32f, distance));
                if (opacity <= 0f) return;
                float halfWidth = highlighted ? 2f : 1f;
                GUI.color = highlighted ? (IsResizingEdge && SnapMatched ? SnapColor : Color.white) : new Color(.3f, 1f, .8f, opacity);
                GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(a.x, a.y, 0),
                    Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
                GUI.DrawTexture(new Rect(0, -halfWidth, delta.magnitude, halfWidth * 2f), Texture2D.whiteTexture);
            }
            for (int i = 0; allowResize && i < order.Length; i++)
                DrawLine(order[i], order[(i + 1) % order.Length], !upper && i == highlightedEdge);
            if (wallVolume)
            {
                for (int i = 0; i < order.Length; i++)
                {
                    int top = order[i] + 4;
                    DrawLine(order[i], top);
                    DrawLine(top, order[(i + 1) % order.Length] + 4, upper && i == highlightedEdge);
                }
            }
            GUI.matrix = matrix;
            for (int i = 0; i < HandleCount; i++)
            {
                var p = Gui(screen[i]);
                float amount = !revealOnApproach || i == active ? 1f : CurveScreenHandles.Proximity(p);
                if (amount <= 0f) continue;
                float r = (i == 0 ? 11f : 9f) * Mathf.Lerp(.55f, 1f, amount);
                GUI.color = new Color(.04f, .09f, .1f, .95f * amount);
                GUI.DrawTexture(new Rect(p.x-r-2,p.y-r-2,(r+2)*2,(r+2)*2),circle);
                Color color = i == active ? (SnapMatched ? SnapColor : Color.white) : i == 0 ? new Color(1,.75f,.2f) : new Color(.3f,1,.8f);
                if(scaleMode==HandleScaleMode.Deck && i>=5)
                {
                    color=i==active?Color.white:SnapColor;
                    if(i==active)
                    {
                        GUI.color=Color.white;
                        GUI.Box(new Rect(p.x+15,p.y-13,82,26),Mathf.RoundToInt(deck.Thickness*100)+" cm");
                    }
                }
                color.a *= amount;
                GUI.color = color;
                GUI.DrawTexture(new Rect(p.x-r,p.y-r,r*2,r*2),circle);
            }
            if (allowRotation && (active < 0 || IsRotating))
                rotationRing.Draw(Gui(pointer), picked == RotationHandle, IsRotating, target.eulerAngles.y);
            GUI.color=prev;
        }
        // Project the same horizontal circle used for ray hits and yaw.
        sealed class RotationRing
        {
            const float Step = 15f;
            const int Segments = 96;
            readonly Vector2[] rim = new Vector2[Segments];
            Camera camera;
            Plane plane;
            Vector3 pivot;
            float radius;
            Vector2 center, previous, initial;
            bool visible, snapped;
            float rawAngle, applied;

            Vector2 ScreenPoint(Vector2 direction) =>
                camera.WorldToScreenPoint(pivot + new Vector3(direction.x, 0, direction.y) * radius);

            public void Project(Camera view, Vector3 origin)
            {
                camera = view;
                pivot = origin;
                plane = new Plane(Vector3.up, origin);
                var projected = view.WorldToScreenPoint(origin);
                center = projected;
                radius = Vector3.Distance(origin, view.ScreenToWorldPoint(projected + Vector3.right * 88f));
                visible = projected.z > view.nearClipPlane + radius && radius > 0f;
                if (!visible) return;
                for (int i = 0; i < Segments; i++)
                {
                    float angle = i * (2f * Mathf.PI / Segments);
                    rim[i] = ScreenPoint(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                }
            }

            Vector2 Offset(Vector2 pointer)
            {
                if (!visible) return Vector2.zero;
                var ray = camera.ScreenPointToRay(pointer);
                if (!plane.Raycast(ray, out float distance)) return Vector2.zero;
                var local = (ray.GetPoint(distance) - pivot) / radius;
                return new Vector2(local.x, local.z);
            }

            float DistanceToRim(Vector2 pointer)
            {
                float distance = float.PositiveInfinity;
                for (int i = 0; i < Segments; i++)
                    distance = Mathf.Min(distance, SegmentDistance(pointer, rim[i], rim[(i + 1) % Segments]));
                return distance;
            }

            public bool Hit(Vector2 pointer) =>
                visible && DistanceToRim(pointer) <= 9f && Offset(pointer).sqrMagnitude > .04f;

            public void Begin(Vector2 pointer)
            {
                previous = Offset(pointer);
                initial = previous.normalized;
                rawAngle = applied = 0f;
                snapped = false;
            }

            public float Drag(Vector2 pointer, bool snap)
            {
                var offset = Offset(pointer);
                if (offset.sqrMagnitude < .04f) previous = Vector2.zero;
                else
                {
                    if (previous != Vector2.zero && (Vector2.Dot(previous, offset) >= 0 ||
                        SegmentDistance(Vector2.zero, previous, offset) >= .2f))
                    {
                        float cross = previous.x * offset.y - previous.y * offset.x;
                        rawAngle -= Mathf.Atan2(cross, Vector2.Dot(previous, offset)) * Mathf.Rad2Deg;
                    }
                    previous = offset;
                }
                snapped = snap;
                applied = snap ? Mathf.Round(rawAngle / Step) * Step : rawAngle;
                return applied;
            }

            public void Draw(Vector2 pointer, bool hovered, bool held, float yaw)
            {
                if (!visible) return;
                var p = Gui(center);
                float opacity = held || hovered ? 1f : Mathf.Lerp(.68f, .32f, Mathf.InverseLerp(0, 54, DistanceToRim(pointer)));
                var tint = held && snapped ? SnapColor : hovered ? Color.white : new Color(.47f,.87f,1f);
                tint.a = opacity;
                GUI.color = tint;
                var matrix = GUI.matrix;
                void Stroke(Vector2 a, Vector2 b, float width)
                {
                    var d = b - a;
                    GUI.matrix = matrix * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), Vector3.one);
                    GUI.DrawTexture(new Rect(-.5f, -width * .5f, d.magnitude + 1f, width), Texture2D.whiteTexture);
                }
                for (int i = 0; i < Segments; i++)
                {
                    var a = Gui(rim[i]);
                    Stroke(a, Gui(rim[(i + 1) % Segments]), hovered ? 3f : 2f);
                    if (i % 4 == 0) Stroke(a, Vector2.Lerp(a, p, i % 24 == 0 ? .14f : .075f), 2f);
                }
                GUI.matrix = matrix;
                if (!held && !hovered) return;

                void Marker(Vector2 pos, float radius, Color color)
                {
                    GUI.color = color;
                    GUI.DrawTexture(new Rect(pos.x-radius,pos.y-radius,2*radius,2*radius),CurveScreenHandles.Dot);
                }
                var direction = held ? (Vector2)(Quaternion.AngleAxis(-applied, Vector3.forward) * initial)
                                     : Offset(pointer).normalized;
                var grip = Gui(ScreenPoint(direction));
                var dark = new Color(.04f,.09f,.1f,.94f);
                if (held) Marker(Gui(ScreenPoint(initial)), 4f, SnapColor);
                Marker(grip, 8f, dark);
                Marker(grip, 5.5f, tint);
                if (!held) return;
                var label = new Rect(Mathf.Clamp(p.x - 30, 0, Screen.width - 60),
                    Mathf.Clamp(p.y + 23, 0, Screen.height - 24), 60, 24);
                GUI.color = dark;
                GUI.DrawTexture(label, Texture2D.whiteTexture);
                GUI.color = tint;
                GUI.Label(label, (Mathf.RoundToInt(yaw) % 360) + "°", GUI.skin.box);
            }
        }

        bool IsOuterEdge(int start, int end)
        {
            // A projected edge is on the silhouette when every corner lies on one side.
            Vector2 origin = screen[start];
            Vector2 direction = (screen[end] - origin).normalized;
            float min = 0f, max = 0f;
            int count = wallVolume ? 8 : 4;
            for (int i = 1; i <= count; i++)
            {
                Vector2 offset = screen[i] - origin;
                float side = direction.x * offset.y - direction.y * offset.x;
                min = Mathf.Min(min, side);
                max = Mathf.Max(max, side);
            }
            return min >= -.05f || max <= .05f;
        }
    }
}
