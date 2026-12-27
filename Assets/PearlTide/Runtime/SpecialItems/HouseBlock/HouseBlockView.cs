using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using PearlTide.Presentation.BuildingGeometry;
namespace PearlTide.Presentation
{
    // Parameter source and overlapping edit previews. Final geometry belongs to the building pipeline.
    public sealed class HouseBlockView : MonoBehaviour, IAlignmentFootprint
    {
        Bounds IAlignmentFootprint.AlignmentBounds
        {
            get
            {
                var center = Vector3.up * (wallBase + wallHeight * .5f);
                var bounds = new Bounds(transform.TransformPoint(center),Vector3.zero);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                        bounds.Encapsulate(transform.TransformPoint(center +
                            new Vector3(x * width * .5f, 0, z * depth * .5f)));
                return bounds;
            }
        }

        public bool fixedGeometry, terrace, flatRoof, openPavilion, openTop;
        public bool SupportsUpperFloor=>terrace||flatRoof&&!openTop;
        public float UpperSurfaceOffset=>terrace?.23f:0f;
        [System.NonSerialized] public int floorIndex;
        public float width=9, depth=7.8f, wallHeight=4.95f, wallBase=.26f, wallThickness=.1f, roofHeight=1.8f, sideEave=.5f;
        public Material wallMaterial, roofMaterial, timberMaterial, ropeMaterial;

        internal BuildingPartKind RoofShape => Definition ? Definition.roofShape : BuildingPartKind.FlatRoof;
        internal HouseBlockDefinition Definition { get; set; }
        internal RoofMaterialOption SelectedRoofMaterial { get; private set; }
        internal HouseBlockNode MaterialState { get; private set; }
        internal float BalconyExtension { get; private set; }
        internal float RidgeFrontInset { get; private set; }
        internal float RidgeBackInset { get; private set; }
        internal float ConeHeightMultiplier { get; private set; }=3f;
        readonly Dictionary<string,(Material source,string tint,Material result)> finishes = new();
        Transform walls;
        internal Vector2[] Footprint { get; private set; }
        internal Vector2[] RoofFootprint { get; private set; }
        (Vector2[] shape,Vector2 span,float thickness) deckCutKey;
        Vector2[] deckCut;
        internal Vector2[] DeckCutBoundary(float thickness)
        {
            var scale=transform.lossyScale;
            var span=new Vector2(width*scale.x,depth*scale.z);
            var key=(Footprint,span,thickness);
            if(deckCut!=null && deckCutKey.Equals(key))return deckCut;
            deckCutKey=key;
            deckCut=HousePlanGeometry.Expand(HousePlanGeometry.Scale(Footprint ?? HouseFootprint.Rectangle,span.x,span.y),thickness);
            for(int i=0;i<deckCut.Length;i++)deckCut[i]=new Vector2(deckCut[i].x/scale.x,deckCut[i].y/scale.z);
            return deckCut;
        }
        DryFootprint air;
        internal DryFootprint AirFootprint
        {
            get
            {
                if(air!=null)return air;
                if(!Definition || !Definition.IsFrame)return air=new DryFootprint(Footprint??HouseFootprint.Rectangle);
                var outline=new List<Vector2>();
                for(int i=0;i<Definition.frameSections.Length;i++)
                    outline.Add(new Vector2(SectionWidth(i)*.5f,SectionBase(i)/InteriorHeight));
                float crown=Definition.frameSections[Definition.frameSections.Length-1].topWidth*.5f;
                outline.Add(new Vector2(crown,1));
                if(crown>0)outline.Add(new Vector2(-crown,1));
                for(int i=Definition.frameSections.Length-1;i>=0;i--)
                    outline.Add(new Vector2(-SectionWidth(i)*.5f,SectionBase(i)/InteriorHeight));
                return air=new DryFootprint(outline);
            }
        }
        Vector3 outlineScale;
        Vector2 roofCenterXZ;
        internal Vector3 RoofCenter => new Vector3(roofCenterXZ.x*width,wallBase+wallHeight,roofCenterXZ.y*depth);

        internal void SetFootprint(Vector2[] points)
        {
            bool same=ReferenceEquals(points,Footprint) || points!=null && Footprint!=null && points.SequenceEqual(Footprint);
            if(Definition && Definition.IsFrame)return;
            if(same && (points==null || outlineScale==transform.localScale))return;
            bool rebuildWalls=points?.Length!=Footprint?.Length;
            Footprint=points;
            RoofFootprint=HouseFootprint.RoofOutline(points);
            roofCenterXZ=HouseFootprint.RoofCenter(points);
            air=null;
            outlineScale=transform.localScale;
            if(openPavilion)return;
            if(rebuildWalls && walls)
            {
                walls.gameObject.SetActive(false);
                walls.SetParent(null,false);
                BuildingGeometry.MeshBuilder.Release(walls.gameObject);
                walls=null;
            }
            if(points==null)EnsureWalls();
            else
            {
                if(!walls)walls=Child("Walls");
                // Cancel horizontal block scale before orienting walls so sloping edges keep perpendicular colliders.
                walls.localScale=new Vector3(1/outlineScale.x,1,1/outlineScale.z);
                var span=new Vector2(width*outlineScale.x,depth*outlineScale.z);
                for(int i=0;i<points.Length;i++)
                {
                    var a=Vector2.Scale(points[i],span);
                    var b=Vector2.Scale(points[(i+1)%points.Length],span);
                    var edge=b-a;
                    var midpoint=(a+b)*.5f;
                    if(i==walls.childCount)Wall("Edge "+(i+1),Vector3.zero,Vector3.one,CutAxis.Z);
                    var wall=walls.GetChild(i);
                    wall.localPosition=new Vector3(midpoint.x,wallBase+wallHeight*.5f,midpoint.y);
                    wall.localRotation=Quaternion.LookRotation(new Vector3(edge.y,0,-edge.x));
                    wall.localScale=new Vector3(edge.magnitude,wallHeight,wallThickness);
                    var part=wall.GetComponent<HouseVisualPart>();
                    part.outwardNormal=Vector3.forward;
                    part.floorIndex=floorIndex;
                    wall.GetComponent<Renderer>().sharedMaterial=Finish(HouseBlockNode.WallSlot,wallMaterial);
                }
            }
            List<Vector2> slab=null;
            if(points!=null && floor)
            {
                var span=new Vector2(width*outlineScale.x,depth*outlineScale.z);
                var polygon=RuntimeCutSurface.Path(points.Select(p=>Vector2.Scale(p,span)).ToList());
                var inner=PearlClipperLib.Clipper.InflatePaths(new PearlClipperLib.Paths64{polygon},-wallThickness*.5*100000,
                    PearlClipperLib.JoinType.Miter,PearlClipperLib.EndType.Polygon);
                if(inner.Count>0)slab=inner.OrderByDescending(r=>System.Math.Abs(PearlClipperLib.Clipper.Area(r))).First()
                    .Select(p=>new Vector2((float)(p.X/100000d)/(outlineScale.x*floor.localScale.x),
                                           (float)(p.Y/100000d)/(outlineScale.z*floor.localScale.z))).ToList();
            }
            if(floor)floor.GetComponent<RuntimeCutSurface>().SetRoomOutline(slab);
            if(ceiling)ceiling.GetComponent<RuntimeCutSurface>().SetRoomOutline(slab);
        }

        internal Material Finish(string slot,Material fallback,int section=0) =>
            finishes.TryGetValue(FinishKey(slot,section),out var finish) ? finish.result : fallback;

        static string FinishKey(string slot,int section)=>section==0 ? slot : section+"/"+slot;

        bool SyncFinishSlots(HouseBlockNode node,int section)
        {
            bool bindingChanged=false;
            foreach(var slot in Definition.MaterialSlots())
            {
                if(section>0 && !slot.interior)continue;
                var choice=slot.Resolve(node.MaterialId(slot.id));
                if(choice==null || !choice.material)continue;
                node.surfaceColors.TryGetValue(slot.id,out var hex);
                string key=FinishKey(slot.id,section);
                finishes.TryGetValue(key,out var old);
                if(old.source==choice.material && old.tint==hex)continue;
                var material=choice.material;
                if(hex!=null && ColorUtility.TryParseHtmlString("#"+hex,out var color))
                {
                    material=old.source==choice.material && old.result && old.result!=old.source
                        ? old.result : new Material(choice.material){hideFlags=HideFlags.DontSave};
                    if(material.HasProperty("_TipColor"))
                    {
                        material.SetColor("_TipColor",color);
                        material.SetColor("_BaseColor",Color.Lerp(Color.black,color,.64f));
                    }
                    else material.color=color;
                }
                if(old.result && old.result!=old.source && old.result!=material)BuildingGeometry.MeshBuilder.Release(old.result);
                bindingChanged|=old.result!=material;
                finishes[key]=(choice.material,hex,material);
            }
            return bindingChanged;
        }

        internal void SyncFrameFinishes(BuildingDocument document,HouseBlockNode node)
        {
            if(!Definition.IsFrame || Definition.frameSections.Length<2)return;
            bool changed=false;
            for(int section=1;section<Definition.frameSections.Length;section++)
            {
                var draft=new HouseBlockNode();
                var floor=document.Children(node.parentId).OfType<HouseFloorNode>()
                    .FirstOrDefault(candidate=>candidate.index==node.floorIndex+section);
                if(floor!=null)Definition.ApplyFinishDefaults(draft,floor.finishDefaults);
                changed|=SyncFinishSlots(draft,section);
                if(frameFloors[section])frameFloors[section].GetComponent<Renderer>().sharedMaterial=
                    Finish(HouseBlockNode.FloorSlot,timberMaterial,section);
            }
            if(changed)GetComponentInParent<HouseRoomConnectivity>(true)?.FinishBindingsChanged();
        }

        internal void SyncFinishes(HouseBlockNode node)
        {
            if(!Definition)return;
            bool bindingChanged=SyncFinishSlots(node,0);
            if(bindingChanged)GetComponentInParent<HouseRoomConnectivity>(true)?.FinishBindingsChanged();
            if(walls && !openPavilion)
                foreach(Transform wall in walls)
                {
                    bool lining=Definition.IsFrame && wall.GetComponent<HouseVisualPart>().kind==HouseVisualPartKind.Support;
                    var part=wall.GetComponent<HouseVisualPart>();
                    wall.GetComponent<Renderer>().sharedMaterial=Finish(lining?HouseBlockNode.InteriorWallSlot:HouseBlockNode.WallSlot,
                        wallMaterial,lining?Mathf.Max(0,part.floorIndex-floorIndex):0);
                    if(wall.TryGetComponent<RuntimeCutSurface>(out var cut))cut.RefreshSiding();
                }
            if(floor)floor.GetComponent<Renderer>().sharedMaterial=Finish(HouseBlockNode.FloorSlot,timberMaterial);
            if(Definition.IsFrame)
                foreach(var part in GetComponentsInChildren<HouseVisualPart>())
                {
                    if(part.kind==HouseVisualPartKind.Floor)part.GetComponent<Renderer>().sharedMaterial=Finish(HouseBlockNode.FloorSlot,timberMaterial);
                }
            if(ceiling)ceiling.GetComponent<Renderer>().sharedMaterial=Finish(flatRoof ? HouseBlockNode.RoofSlot : HouseBlockNode.CeilingSlot,wallMaterial);
            if(flatRoof && Definition.editableEaves)
            {
                if(!TryGetComponent<VerandaDetails>(out var details))details=gameObject.AddComponent<VerandaDetails>();
                details.Sync(this,node);
            }
        }

        void OnDestroy()
        {
            if(pavilionPicker)BuildingGeometry.MeshBuilder.Release(pavilionPicker.sharedMesh);
            foreach(var finish in finishes.Values)
                if(finish.result && finish.result!=finish.source)BuildingGeometry.MeshBuilder.Release(finish.result);
        }

        Transform floor, ceiling;

        // The shared preview renderer belongs to the house. Keep the pick surface
        // on this block so existing selection rays resolve its NodeView.
        MeshCollider pavilionPicker;
        BuildingPartResult pickedRoof;
        internal void SetPavilionPicker(BuildingPartResult roof,Matrix4x4 houseToBlock)
        {
            if(ReferenceEquals(pickedRoof,roof))return;
            if(!pavilionPicker)pavilionPicker=gameObject.AddComponent<MeshCollider>();
            var previous=pavilionPicker.sharedMesh;
            var faces=roof.Surfaces.Where(s=>s.IsRoofAssembly && !s.Region.IsEmpty).ToList();
            pavilionPicker.sharedMesh=faces.Count==0 ? null : PlanarSurfaceMeshBuilder.Build(faces,houseToBlock,"Pavilion selection");
            if(previous)BuildingGeometry.MeshBuilder.Release(previous);
            pickedRoof=roof;
        }

        internal void ShowCoreSurfaces(HouseRoomConnectivity owner,bool visible)
        {
            if(pavilionPicker)pavilionPicker.enabled=visible;
            foreach(var surface in GetComponentsInChildren<RuntimeCutSurface>(true))
                surface.SetBuildingPipeline(owner,visible);
        }

        internal const int RiseHandle=2, OverhangHandle=3, LeftEdgeHandle=6, RightEdgeHandle=7,FrontEdgeHandle=8,BackEdgeHandle=9;
        internal Vector3 RoofStretch => transform.lossyScale / Mathf.Max(.0001f,MaterialState?.transform.scale ?? 1f);
        internal BuildingPartParameters RoofParameters()=>new BuildingPartParameters {
            Id="roof", SupportHeight=openPavilion ? wallHeight : 0, Kind=RoofShape, Ceiling=Definition && Definition.FollowsRoof(MaterialState) ? CeilingSurface.Vault : CeilingSurface.Default, Footprint=RoofFootprint, FloorIndex=floorIndex, Center=RoofCenter,
            Length=RoofShape==BuildingPartKind.Balcony ? BalconyExtension : depth+sideEave*2/(RoofShape==BuildingPartKind.AdjustableRidgeRoof ? RoofStretch.z : 1),
            Width=width+sideEave*2/(RoofShape==BuildingPartKind.AdjustableRidgeRoof ? RoofStretch.x : 1), RidgeHeight=roofHeight/RoofStretch.y*(RoofShape==BuildingPartKind.ConeRoof ? ConeHeightMultiplier : (MaterialState?.ridgeRise ?? 1f)),
            ConeRadiusScale=MaterialState?.coneRadiusScale ?? 1f, WallLength=depth, WallWidth=width,
            FrontExtension=(MaterialState?.frontExtension ?? 0)/RoofStretch.z, BackExtension=(MaterialState?.backExtension ?? 0)/RoofStretch.z,
            LeftExtension=(MaterialState?.leftExtension ?? 0)/(RoofShape==BuildingPartKind.AdjustableRidgeRoof ? RoofStretch.x : 1), RightExtension=(MaterialState?.rightExtension ?? 0)/(RoofShape==BuildingPartKind.AdjustableRidgeRoof ? RoofStretch.x : 1),
            RidgeFrontInset=RidgeFrontInset/RoofStretch.z,
            RidgeBackInset=RoofShape==BuildingPartKind.Balcony ? RidgeBackInset : RidgeBackInset/RoofStretch.z
        };

        // Anchor the radius handle to an actual eave vertex, including on asymmetric footprints.
        (Vector2[] outline,Vector3 scale,float width,float depth,float eave,float thickness) radiusKey;
        Vector3 baseEaveOffset;
        internal Vector3 BaseEaveOffset()
        {
            var scale=transform.lossyScale;
            var house=GetComponentInParent<HouseRoomConnectivity>();
            var key=(RoofFootprint,scale,width,depth,sideEave,house ? Mathf.Max(.001f,house.wallThickness) : .1f);
            if(radiusKey.Equals(key))return baseEaveOffset;
            var part=new BuildingPart(RoofParameters(),Matrix4x4.Scale(scale),"roof");
            var ring=BuildingPartSolver.BaseConeEaves(part,key.Item6);
            var outer=ring[0];
            foreach(var point in ring)if(point.x>outer.x)outer=point;
            var offset=outer-part.Center;
            baseEaveOffset=new Vector3(offset.x/scale.x,0,offset.z/scale.z);
            radiusKey=key;
            return baseEaveOffset;
        }
        internal void HandleEdge(int side,HouseBlockNode node,out Vector3 a,out Vector3 b)
        {
            if(Definition && Definition.IsFrame && (side==FrontEdgeHandle || side==BackEdgeHandle))
            {
                var cover=FrameCover(Definition.frameRoofs[0],node,0);
                float z=cover.Center.z+(side==FrontEdgeHandle?1:-1)*cover.Length*.5f;
                a=new Vector3(cover.Width*.5f,cover.Center.y,z);
                b=new Vector3(-cover.Width*.5f,cover.Center.y,z);
                return;
            }
            var walls=HousePlanGeometry.Scale(RoofFootprint ?? HouseFootprint.Rectangle,width,depth);
            bool ridge=RoofShape==BuildingPartKind.AdjustableRidgeRoof;
            if(flatRoof)
            {
                var offsets=new Vector4(node.leftExtension,node.rightExtension,node.frontExtension,node.backExtension);
                var span=new Vector3(width*.5f,0,depth*.5f);
                float y0=wallBase+wallHeight;
                var x=side==LeftEdgeHandle || side==RightEdgeHandle;
                var dir=x?Vector3.right:Vector3.forward;
                var edge=x?Vector3.forward*span.z:Vector3.right*span.x;
                float offset=offsets[side-LeftEdgeHandle]/(x?RoofStretch.x:RoofStretch.z);
                var center=Vector3.up*y0+dir*((side==LeftEdgeHandle || side==BackEdgeHandle?-1:1)*((x?span.x:span.z)+offset));
                a=center-edge;b=center+edge;
                return;
            }
            var ring=ridge ? HousePlanGeometry.Expand(walls,sideEave/RoofStretch.z,node.frontExtension/RoofStretch.z,node.backExtension/RoofStretch.z,sideEave/RoofStretch.x,node.leftExtension/RoofStretch.x,node.rightExtension/RoofStretch.x)
                : HousePlanGeometry.BalconyOutline(walls,BuildingPartSolver.DefaultWallThickness,node.frontEave,node.backEave,node.leftExtension,node.rightExtension);
            var direction=side==LeftEdgeHandle ? Vector2.left : side==RightEdgeHandle ? Vector2.right : side<0 || side==BackEdgeHandle ? Vector2.down : Vector2.up;
            int best=0;
            float score=float.NegativeInfinity;
            for(int i=0;i<ring.Length;i++)
            {
                var edge=ring[(i+1)%ring.Length]-ring[i];
                var outward=new Vector2(edge.y,-edge.x).normalized;
                float alignment=Vector2.Dot(outward,direction);
                if(alignment>score){best=i;score=alignment;}
            }
            var p=ring[best];var q=ring[(best+1)%ring.Length];
            float y=RoofCenter.y+(ridge?0:.1f);
            a=new Vector3(p.x,y,p.y);b=new Vector3(q.x,y,q.y);
        }
        public Vector3 Handle(int side,HouseBlockNode node)
        {
            if(side==FrontEdgeHandle || side==BackEdgeHandle || side==LeftEdgeHandle || side==RightEdgeHandle || RoofShape==BuildingPartKind.Balcony)
            {
                HandleEdge(side,node,out var a,out var b);
                return (a+b)*.5f;
            }
            if(Definition && Definition.IsFrame)
            {
                var cover=FrameCover(Definition.frameRoofs[0],node,0);
                if(side==-1 || side==1)
                {
                    float inset=side>0 ? cover.RidgeFrontInset : cover.RidgeBackInset;
                    return cover.Center+new Vector3(0,cover.RidgeHeight,side*(cover.Length*.5f-inset));
                }
                return cover.Center+Vector3.right*(cover.Width*.5f)+Vector3.forward*(cover.Length*.5f);
            }
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof && side==RiseHandle)
                return (Handle(-1,node)+Handle(1,node))*.5f;
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof && side==OverhangHandle && RoofFootprint==null)
                return RoofCenter+Vector3.right*(width*.5f+node.ridgeOverhang/RoofStretch.x);
            if(RoofShape==BuildingPartKind.ConeRoof)return RoofCenter+(side>0
                ? Vector3.up*(roofHeight*node.coneHeightMultiplier/RoofStretch.y) : BaseEaveOffset()*node.coneRadiusScale);
            if(RoofFootprint!=null && (RoofShape==BuildingPartKind.AdjustableRidgeRoof || RoofShape==BuildingPartKind.Balcony))
            {
                var scale=transform.lossyScale;
                var walls=BuildingGeometry.HousePlanGeometry.Scale(RoofFootprint,width*scale.x,depth*scale.z);
                var origin=new Vector2(RoofCenter.x*scale.x,RoofCenter.z*scale.z);
                for(int i=0;i<walls.Length;i++)walls[i]-=origin;
                bool ridge=RoofShape==BuildingPartKind.AdjustableRidgeRoof;
                var houseView=GetComponentInParent<HouseRoomConnectivity>();
                var ring=ridge ? BuildingGeometry.HousePlanGeometry.RidgeEaves(walls,sideEave*scale.x/RoofStretch.x,sideEave*scale.z/RoofStretch.z,node.backEave*scale.z/RoofStretch.z,node.frontEave*scale.z/RoofStretch.z,node.leftExtension*scale.x/RoofStretch.x,node.rightExtension*scale.x/RoofStretch.x,node.frontExtension*scale.z/RoofStretch.z,node.backExtension*scale.z/RoofStretch.z)
                    : BuildingGeometry.HousePlanGeometry.Expand(walls,houseView?houseView.wallThickness:.1f,node.frontEave*scale.z);
                if(side==OverhangHandle && ridge)
                {
                    var edge=ring[0];
                    foreach(var vertex in ring)if(vertex.x>edge.x)edge=vertex;
                    return RoofCenter+new Vector3(edge.x/scale.x,0,edge.y/scale.z);
                }
                var ends=ridge ? BuildingGeometry.HousePlanGeometry.RidgeEnds(ring,node.backEave*scale.z/RoofStretch.z,node.frontEave*scale.z/RoofStretch.z)
                    : BuildingGeometry.HousePlanGeometry.CenterSpan(ring);
                return RoofCenter+new Vector3(0,ridge?roofHeight*node.ridgeRise/RoofStretch.y:.1f/scale.y,(side>0?ends.y:ends.x)/scale.z);
            }
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof)return new Vector3(0,wallBase+wallHeight+roofHeight*node.ridgeRise/RoofStretch.y,side*(depth*.5f+(sideEave+(side>0?node.frontExtension:node.backExtension))/RoofStretch.z-(side>0?node.frontEave:node.backEave)/RoofStretch.z));
            var balcony=RoofShape==BuildingPartKind.Balcony;
            var house=balcony?GetComponentInParent<HouseRoomConnectivity>():null;
            float outer=house?house.wallThickness/Mathf.Max(.0001f,transform.lossyScale.z):0;
            return new Vector3(0,wallBase+wallHeight+(balcony?.1f/Mathf.Max(.0001f,Mathf.Abs(transform.lossyScale.y)):0),side*(depth*.5f+outer+(side>0?node.frontEave:node.backEave)));
        }
        internal void BuildCore(HouseBlockDefinition template)
        {

            Definition=template;
            width = template.width;
            depth = template.depth;
            wallHeight = template.wallHeight;
            wallBase = template.wallBase;
            wallThickness = .1f;
            wallMaterial = Resources.Load<Material>("PearlTide/Materials/HouseWall");
            timberMaterial = Resources.Load<Material>("PearlTide/Materials/HouseTimber");
            roofMaterial = Resources.Load<Material>("PearlTide/Materials/ConeThatchRoof");
            flatRoof = template.flatRoof; openTop = false; openPavilion = template.openPavilion;
            if(openPavilion){roofHeight=template.pavilionRise;return;}
            if(template.IsFrame){BuildFrameSurfaces();return;}
            EnsureWalls();

            const float slab = .12f;
            var size = new Vector3(width - wallThickness, slab, depth - wallThickness);
            floor = Box(transform, "Room Floor", Vector3.up * (wallBase + .1f - slab * .5f), size, wallMaterial).transform;
            floor.gameObject.AddComponent<RuntimeCutSurface>().axis = CutAxis.Y;
            ceiling = Box(transform, "Room Ceiling", Vector3.up * (wallBase + wallHeight - .2f + slab * .5f), size, wallMaterial).transform;
            ceiling.gameObject.AddComponent<RuntimeCutSurface>().axis = CutAxis.Y;
            ceiling.gameObject.AddComponent<HouseVisualPart>().kind = HouseVisualPartKind.Roof;

        }

        public void EnsureWalls()
        {
            if(fixedGeometry || openPavilion)return;
            if(!walls)
            {
                walls=Child("Walls");
                Wall("West",new Vector3(-width/2,wallBase+wallHeight/2,0),new Vector3(wallThickness,wallHeight,depth),CutAxis.X);
                Wall("East",new Vector3(width/2,wallBase+wallHeight/2,0),new Vector3(wallThickness,wallHeight,depth),CutAxis.X);
                Wall("North",new Vector3(0,wallBase+wallHeight/2,depth/2),new Vector3(width+wallThickness,wallHeight,wallThickness),CutAxis.Z);
                Wall("South",new Vector3(0,wallBase+wallHeight/2,-depth/2),new Vector3(width+wallThickness,wallHeight,wallThickness),CutAxis.Z);

            }
        }
        BuildingPart lastGableRoof;
        Transform lastGableWalls;
        Vector2[] lastGableFootprint;

        internal void SyncGableWalls()
        {
            if(!walls || !Definition || Definition.IsFrame || openPavilion)return;
            // The stock twelve-sided canopy is convex, so the editing wall
            // can use the same plane intersection as a hipped roof.
            if(RoofShape!=BuildingPartKind.AdjustableRidgeRoof &&
                !(RoofShape==BuildingPartKind.ConeRoof && RoofFootprint==null))return;
            var scale=Matrix4x4.Scale(transform.lossyScale);
            var roof=new BuildingPart(RoofParameters(),scale,"roof");
            if(lastGableWalls==walls && lastGableFootprint==Footprint && roof.SameParameters(lastGableRoof))return;
            lastGableRoof=roof;
            lastGableWalls=walls;
            lastGableFootprint=Footprint;
            var house=GetComponentInParent<HouseRoomConnectivity>();
            float thickness=house ? Mathf.Max(.001f,house.wallThickness) : wallThickness;
            var slopes=BuildingPartSolver.UncutSlopes(roof,thickness);
            foreach(Transform wall in walls)
            {
                var surface=wall.GetComponent<RuntimeCutSurface>();
                if(!surface || surface.axis==CutAxis.Y)continue;
                var matrix=scale*transform.worldToLocalMatrix*wall.localToWorldMatrix;
                bool alongZ=surface.axis==CutAxis.X;
                var tangent=matrix.MultiplyVector(alongZ?Vector3.forward:Vector3.right);
                var start=matrix.MultiplyPoint3x4(Vector3.zero)-tangent*.5f;
                start.y=wallBase*transform.lossyScale.y;
                var plane=new PlaneData(start,tangent,Vector3.up,Vector3.Cross(tangent,Vector3.up));
                var outward=matrix.MultiplyVector(wall.GetComponent<HouseVisualPart>().outwardNormal).normalized;
                var profile=GableWallShell.Profile(roof,slopes,plane,tangent.magnitude,BuildingPartSolver.RoofDepth,outward*thickness);
                if(profile.Count<3)continue;
                float baseHeight=wallHeight*transform.lossyScale.y;
                // The lower wall always reaches the plate, including the two ends underneath the eaves.
                for(int i=0;i<profile.Count;i++)
                    if(profile[i].y>0)profile[i]=new Vector2(profile[i].x,Mathf.Max(baseHeight,profile[i].y));
                float height=profile.Max(p=>p.y);
                var size=wall.localScale;
                size.y=height/transform.lossyScale.y;
                wall.localScale=size;
                var pos=wall.localPosition;
                pos.y=wallBase+size.y*.5f;
                wall.localPosition=pos;
                for(int i=0;i<profile.Count;i++)
                {
                    var p=new Vector2(profile[i].x/tangent.magnitude-.5f,profile[i].y/height-.5f);
                    profile[i]=alongZ ? new Vector2(p.y,p.x) : p;
                }
                surface.SetRoomOutline(profile);
            }
        }

        public void Sync(HouseBlockNode node)
        {
            MaterialState=node;
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof)sideEave=node.ridgeOverhang;
            if(!Definition || !Definition.IsFrame)SetFootprint(node.footprint);
            SelectedRoofMaterial=Definition?Definition.RoofMaterial(node.roofMaterialId):null;
            BalconyExtension=node.frontEave;
            ConeHeightMultiplier=node.coneHeightMultiplier;
            RidgeFrontInset=node.frontEave;RidgeBackInset=node.backEave;
            EnsureWalls();
            SyncGableWalls();
            SyncFinishes(node);
            float inverseY=1f/Mathf.Max(.0001f,Mathf.Abs(transform.lossyScale.y));
            if(Definition && Definition.IsFrame)SyncFrameFloorThickness(inverseY);
            else if(floor)
            {
                var size=floor.localScale;size.y=.12f*inverseY;floor.localScale=size;
                floor.localPosition=Vector3.up*(wallBase+FloorCeilingSolver.FloorTopOffset*inverseY-size.y*.5f);
            }
            if(ceiling && Definition && Definition.SupportsCeilingShape)
                ceiling.gameObject.SetActive(!Definition.FollowsRoof(node));
            if(ceiling && !(Definition && Definition.IsFrame))ceiling.localPosition=Vector3.up*(wallBase+wallHeight-.2f*inverseY+ceiling.localScale.y*.5f);
        }
        Transform Child(string label){var t=new GameObject(label).transform;t.SetParent(transform,false);return t;}
        void Wall(string label,Vector3 position,Vector3 size,CutAxis axis){var go=Box(walls,label,position,size,wallMaterial);go.AddComponent<RuntimeCutSurface>().axis=axis;var part=go.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Wall;part.outwardNormal=axis==CutAxis.X?Vector3.right*Mathf.Sign(position.x):Vector3.forward*Mathf.Sign(position.z);}
        static GameObject Box(Transform parent,string label,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }
        internal float InteriorHeight=>Definition && Definition.IsFrame ? Definition.SectionBase(Definition.frameSections.Length) : wallHeight;
        float[] frameBases;
        internal float SectionBase(int i)=>frameBases==null || frameBases.Length!=Definition.frameSections.Length+1 ? Definition.SectionBase(i) : frameBases[i];
        float SectionWidth(int i)
        {
            if(i==Definition.frameSections.Length)return Definition.frameSections[i-1].topWidth;
            float y=SectionBase(i);
            for(int j=0;j<Definition.frameSections.Length;j++)
            {
                float low=Definition.SectionBase(j), high=Definition.SectionBase(j+1);
                var section=Definition.frameSections[j];
                if(y<=high)return Mathf.Lerp(section.bottomWidth,section.topWidth,(y-low)/(high-low));
            }
            return 0;
        }
        internal void SyncFrameLevels(BuildingDocument doc,HouseBlockNode block)
        {
            if(!Definition.IsFrame || Definition.frameSections.Length<2 || doc.Find(block.parentId) is not HouseNode house)return;
            int count=Definition.frameSections.Length;
            var levels=new float[count+1];
            for(int i=1;i<count;i++)
            {
                float? ground=HouseBlockDefinition.LevelGround(doc,house,block.floorIndex+i);
                levels[i]=ground.HasValue ? (ground.Value-block.GroundY)/(block.dimensions.y*block.transform.scale) : Definition.SectionBase(i);
            }
            levels[count]=InteriorHeight;
            if(Enumerable.Range(0,count+1).All(i=>Mathf.Abs(levels[i]-SectionBase(i))<.0001f))return;
            frameBases=levels;air=null;
            foreach(var child in GetComponentsInChildren<RuntimeCutSurface>(true).Select(v=>v.transform).Where(t=>t.parent==transform).ToArray())
            {child.gameObject.SetActive(false);child.SetParent(null,false);MeshBuilder.Release(child.gameObject);}
            walls.gameObject.SetActive(false);walls.SetParent(null,false);MeshBuilder.Release(walls.gameObject);
            BuildFrameSurfaces();
        }
        internal bool FitsFrame(Vector3 point)
        {
            float y=point.y-wallBase;
            float bottom=0;
            for(int i=0;i<Definition.frameSections.Length;i++)
            {
                float height=SectionBase(i+1)-SectionBase(i);
                if(y<=bottom+height+.001f)
                {
                    float halfWidth=width*.5f*Mathf.Lerp(SectionWidth(i),SectionWidth(i+1),(y-bottom)/height);
                    return Mathf.Abs(point.x)<=halfWidth+.002f && Mathf.Abs(point.z)<=depth*.5f+wallThickness+.002f;
                }
                bottom+=height;
            }
            return false;
        }

        internal const int DropHandle=4;
        internal BuildingPartParameters FrameCover(HouseFrameRoof roof,HouseBlockNode node,int index)
        {
            float height=SectionBase(roof.section+1)-SectionBase(roof.section);
            float half=width*SectionWidth(roof.section)*.5f;
            float drop=Mathf.Max(.05f,height+RoofExtension(roof)+(node?.frameEaveOffset ?? 0));
            float apex=wallBase+SectionBase(roof.section)+height;
            // A small normal clearance keeps the weather skin outside the structural lining.
            var scale=transform.lossyScale;
            var house=GetComponentInParent<HouseRoomConnectivity>();
            float skin=house ? Mathf.Max(.001f,house.wallThickness) : wallThickness;
            float slope=height*scale.y/(half*scale.x);
            float clearance=(skin+.005f)*Mathf.Sqrt(1+slope*slope)/scale.y;
            float depthScale=node?.dimensions.z ?? 1f;
            float front=(node?.frontExtension ?? 0)/depthScale;
            float back=(node?.backExtension ?? 0)/depthScale;
            return new BuildingPartParameters{Id=index==0?"roof":"roof-"+index,Kind=BuildingPartKind.GableCover,
                FloorIndex=floorIndex+roof.section,Center=Vector3.up*(apex-drop+clearance)+Vector3.forward*((front-back)*.5f),Width=2*half*drop/height,
                Length=depth+2*(node?.ridgeOverhang ?? .5f)/depthScale+front+back,WallLength=depth,WallWidth=width,RidgeHeight=drop,
                RidgeFrontInset=(node?.frontEave ?? Definition.defaultEave)/depthScale,RidgeBackInset=(node?.backEave ?? Definition.defaultEave)/depthScale};
        }
        internal BuildingPartParameters[] FrameParts(HouseBlockNode node)
        {
            var parts=new List<BuildingPartParameters>();
            for(int i=0;i<Definition.frameSections.Length;i++)
            {
                parts.Add(new BuildingPartParameters{Id="section-"+i,Kind=BuildingPartKind.TaperedRoom,FloorIndex=floorIndex+i,
                    Ceiling=i==Definition.frameSections.Length-1 && !Definition.FollowsRoof(node) ? CeilingSurface.FlatFrame : CeilingSurface.Default,
                    Center=Vector3.up*(wallBase+SectionBase(i)),Width=width*SectionWidth(i),
                    WallWidth=width*SectionWidth(i+1),Length=depth,WallLength=depth,RidgeHeight=SectionBase(i+1)-SectionBase(i)});
            }
            for(int i=0;i<Definition.frameRoofs.Length;i++)parts.Add(FrameCover(Definition.frameRoofs[i],node,i));
            return parts.ToArray();
        }
        float RoofExtension(HouseFrameRoof roof)=>roof.extension*wallHeight*(roof.section==0 ? 1f : SectionBase(roof.section)/Definition.SectionBase(roof.section));
        internal float MaxRetract
        {
            get { var r=Definition.frameRoofs[0];return SectionBase(r.section+1)-SectionBase(r.section)+RoofExtension(r)-.05f; }
        }
        internal Vector3 DropAxis
        {
            get { int i=Definition.frameRoofs[0].section;
                return Vector3.down+Vector3.right*(width*.5f*SectionWidth(i)/(SectionBase(i+1)-SectionBase(i))); }
        }

        Transform[] frameFloors;
        void SyncFrameFloorThickness(float inverseY)
        {
            if(ceiling)
            {
                int last=frameFloors.Length-1;
                float y=Mathf.Lerp(SectionBase(last),InteriorHeight,BuildingPartSolver.FrameCeilingFraction);
                ceiling.localPosition=Vector3.up*(wallBase+y+.06f*inverseY);
                ceiling.localScale=new Vector3(width*Mathf.Lerp(SectionWidth(last),SectionWidth(last+1),BuildingPartSolver.FrameCeilingFraction),.12f*inverseY,depth);
            }
            for(int i=0;i<frameFloors.Length;i++)
            {
                var slab=frameFloors[i];
                slab.localPosition=Vector3.up*(wallBase+SectionBase(i)+.04f*inverseY);
                var size=slab.localScale;size.y=.12f*inverseY;slab.localScale=size;
            }
        }

        void BuildFrameSurfaces()
        {
            walls=Child("Walls");
            frameFloors=new Transform[Definition.frameSections.Length];
            for(int i=0;i<Definition.frameSections.Length;i++)
            {
                float h=SectionBase(i+1)-SectionBase(i), bottom=wallBase+SectionBase(i);
                float w=width*SectionWidth(i), top=width*SectionWidth(i+1);
                foreach(int sign in new[]{-1,1})
                {
                    Wall("Gable "+i+"/"+sign,new Vector3(0,bottom+h*.5f,sign*(depth*.5f+wallThickness*.5f)),
                        new Vector3(w,h,wallThickness),CutAxis.Z);
                    var wall=walls.GetChild(walls.childCount-1);
                    var profile=new List<Vector2>{new(-.5f,-.5f),new(.5f,-.5f),new(top/(2*w),.5f)};
                    if(top>0)profile.Add(new Vector2(-top/(2*w),.5f));
                    wall.GetComponent<RuntimeCutSurface>().SetRoomOutline(profile);
                    wall.GetComponent<HouseVisualPart>().floorIndex=i;
                    float run=(w-top)*.5f;
                    var normal=new Vector3(sign*h,run,0).normalized;
                    var side=Box(walls,"Sloped wall "+i+"/"+sign,new Vector3(sign*(w+top)*.25f,bottom+h*.5f,0)+normal*wallThickness*.5f,
                        new Vector3(wallThickness,Mathf.Sqrt(run*run+h*h),depth),wallMaterial);
                    side.transform.localRotation=Quaternion.FromToRotation(Vector3.right*sign,normal);
                    side.AddComponent<RuntimeCutSurface>().axis=CutAxis.X;
                    var part=side.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Support;part.floorIndex=i;
                }
                var slab=Box(transform,"Room floor "+i,Vector3.up*(bottom+.04f),new Vector3(w,.12f,depth),timberMaterial);
                slab.AddComponent<RuntimeCutSurface>().axis=CutAxis.Y;
                var visual=slab.AddComponent<HouseVisualPart>();visual.kind=HouseVisualPartKind.Floor;visual.floorIndex=i;
                frameFloors[i]=slab.transform;
                if(i==0)floor=slab.transform;
                if(i==frameFloors.Length-1)
                {
                    ceiling=Box(transform,"Frame ceiling",Vector3.zero,Vector3.one,wallMaterial).transform;
                    ceiling.gameObject.AddComponent<RuntimeCutSurface>().axis=CutAxis.Y;
                    ceiling.gameObject.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Ceiling;
                    ceiling.gameObject.SetActive(false);
                }
            }
        }
    }
}
