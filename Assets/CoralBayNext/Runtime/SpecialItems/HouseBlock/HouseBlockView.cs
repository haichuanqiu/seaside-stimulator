using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using CoralBayNext.Presentation.BuildingGeometry;
namespace CoralBayNext.Presentation
{
    // Parameter source and overlapping edit previews. Final geometry belongs to the building pipeline.
    public sealed class HouseBlockView : MonoBehaviour
    {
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
        DryFootprint air;
        internal DryFootprint AirFootprint => air ??= new DryFootprint(Footprint ?? HouseFootprint.Rectangle);
        Vector3 outlineScale;
        Vector2 roofCenterXZ;
        internal Vector3 RoofCenter => new Vector3(roofCenterXZ.x*width,wallBase+wallHeight,roofCenterXZ.y*depth);

        internal void SetFootprint(Vector2[] points)
        {
            bool same=ReferenceEquals(points,Footprint) || points!=null && Footprint!=null && points.SequenceEqual(Footprint);
            if(same && (points==null || outlineScale==transform.localScale))return;
            bool rebuildWalls=points?.Length!=Footprint?.Length;
            Footprint=points;
            RoofFootprint=points;
            if(points!=null)
            {
                // Inserting a collinear handle into a stock room keeps its original twelve-sided canopy.
                bool stock=true;
                for(int i=0;i<points.Length && stock;i++)
                {
                    var a=points[i];var b=points[(i+1)%points.Length];
                    stock=(Mathf.Approximately(a.x,b.x) && Mathf.Approximately(Mathf.Abs(a.x),.5f)) ||
                          (Mathf.Approximately(a.y,b.y) && Mathf.Approximately(Mathf.Abs(a.y),.5f));
                }
                if(stock)RoofFootprint=null;
            }
            roofCenterXZ=HouseFootprint.RoofCenter(points);
            air=null;
            outlineScale=transform.localScale;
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
            List<Vector2> slab=points?.Select(p=>new Vector2(p.x*width/floor.localScale.x,p.y*depth/floor.localScale.z)).ToList();
            if(floor)floor.GetComponent<RuntimeCutSurface>().SetRoomOutline(slab);
            if(ceiling)ceiling.GetComponent<RuntimeCutSurface>().SetRoomOutline(slab);
        }

        internal Material Finish(string slot,Material fallback) =>
            finishes.TryGetValue(slot,out var finish) ? finish.result : fallback;

        internal void SyncFinishes(HouseBlockNode node)
        {
            if(!Definition)return;
            foreach(var slot in Definition.MaterialSlots())
            {
                var choice=slot.Resolve(node.MaterialId(slot.id));
                if(choice==null || !choice.material)continue;
                node.surfaceColors.TryGetValue(slot.id,out var hex);
                finishes.TryGetValue(slot.id,out var old);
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
                finishes[slot.id]=(choice.material,hex,material);
            }
            if(walls && !openPavilion)
                foreach(Transform wall in walls)wall.GetComponent<Renderer>().sharedMaterial=Finish(HouseBlockNode.WallSlot,wallMaterial);
            if(floor)floor.GetComponent<Renderer>().sharedMaterial=Finish(HouseBlockNode.FloorSlot,timberMaterial);
            if(ceiling)ceiling.GetComponent<Renderer>().sharedMaterial=Finish(flatRoof ? HouseBlockNode.RoofSlot : HouseBlockNode.CeilingSlot,wallMaterial);
        }

        void OnDestroy()
        {
            foreach(var finish in finishes.Values)
                if(finish.result && finish.result!=finish.source)BuildingGeometry.MeshBuilder.Release(finish.result);
        }

        Transform floor, ceiling;

        internal void ShowCoreSurfaces(HouseRoomConnectivity owner,bool visible)
        {
            foreach(var surface in GetComponentsInChildren<RuntimeCutSurface>(true))
                surface.SetBuildingPipeline(owner,visible);
        }

        internal const int RiseHandle=2, OverhangHandle=3;
        internal BuildingPartParameters RoofParameters()=>new BuildingPartParameters {
            Id="roof", Kind=RoofShape, Footprint=RoofFootprint, FloorIndex=floorIndex, Center=RoofCenter,
            Length=RoofShape==BuildingPartKind.Balcony ? BalconyExtension : depth+sideEave*2,
            Width=width+sideEave*2, RidgeHeight=roofHeight*(RoofShape==BuildingPartKind.ConeRoof ? ConeHeightMultiplier : (MaterialState?.ridgeRise ?? 1f)),
            ConeRadiusScale=MaterialState?.coneRadiusScale ?? 1f, WallLength=depth, WallWidth=width,
            RidgeFrontInset=RidgeFrontInset, RidgeBackInset=RidgeBackInset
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
        public Vector3 Handle(int side,HouseBlockNode node)
        {
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof && side==RiseHandle)
                return (Handle(-1,node)+Handle(1,node))*.5f;
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof && side==OverhangHandle && RoofFootprint==null)
                return RoofCenter+Vector3.right*(width*.5f+node.ridgeOverhang);
            if(RoofShape==BuildingPartKind.ConeRoof)return RoofCenter+(side>0
                ? Vector3.up*(roofHeight*node.coneHeightMultiplier) : BaseEaveOffset()*node.coneRadiusScale);
            if(RoofFootprint!=null && (RoofShape==BuildingPartKind.AdjustableRidgeRoof || RoofShape==BuildingPartKind.Balcony))
            {
                var scale=transform.lossyScale;
                var walls=BuildingGeometry.HousePlanGeometry.Scale(RoofFootprint,width*scale.x,depth*scale.z);
                var origin=new Vector2(RoofCenter.x*scale.x,RoofCenter.z*scale.z);
                for(int i=0;i<walls.Length;i++)walls[i]-=origin;
                bool ridge=RoofShape==BuildingPartKind.AdjustableRidgeRoof;
                var houseView=GetComponentInParent<HouseRoomConnectivity>();
                var ring=ridge ? BuildingGeometry.HousePlanGeometry.RidgeEaves(walls,sideEave*scale.x,sideEave*scale.z,node.backEave*scale.z,node.frontEave*scale.z)
                    : BuildingGeometry.HousePlanGeometry.Expand(walls,houseView?houseView.wallThickness:.1f,node.frontEave*scale.z);
                if(side==OverhangHandle && ridge)
                {
                    var edge=ring[0];
                    foreach(var vertex in ring)if(vertex.x>edge.x)edge=vertex;
                    return RoofCenter+new Vector3(edge.x/scale.x,0,edge.y/scale.z);
                }
                var ends=ridge ? BuildingGeometry.HousePlanGeometry.RidgeEnds(ring,node.backEave*scale.z,node.frontEave*scale.z)
                    : BuildingGeometry.HousePlanGeometry.CenterSpan(ring);
                return RoofCenter+new Vector3(0,ridge?roofHeight*node.ridgeRise:.1f/scale.y,(side>0?ends.y:ends.x)/scale.z);
            }
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof)return new Vector3(0,wallBase+wallHeight+roofHeight*node.ridgeRise,side*(depth*.5f+sideEave-(side>0?node.frontEave:node.backEave)));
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
            wallMaterial = Resources.Load<Material>("Materials/HouseWall");
            timberMaterial = Resources.Load<Material>("Materials/HouseTimber");
            roofMaterial = Resources.Load<Material>("Materials/ConeThatchRoof");
            flatRoof = template.flatRoof; openTop = false; openPavilion = false;
            EnsureWalls();

            const float slab = .12f;
            var size = new Vector3(width + wallThickness, slab, depth + wallThickness);
            floor = Box(transform, "Room Floor", Vector3.up * (wallBase + .1f - slab * .5f), size, wallMaterial).transform;
            floor.gameObject.AddComponent<RuntimeCutSurface>().axis = CutAxis.Y;
            ceiling = Box(transform, "Room Ceiling", Vector3.up * (wallBase + wallHeight - .2f + slab * .5f), size, wallMaterial).transform;
            ceiling.gameObject.AddComponent<RuntimeCutSurface>().axis = CutAxis.Y;
            ceiling.gameObject.AddComponent<HouseVisualPart>().kind = HouseVisualPartKind.Roof;

        }

        public void EnsureWalls()
        {
            if(fixedGeometry)return;
            if(!walls)
            {
                walls=Child("Walls");
                if(openPavilion)
                {
                    foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})
                    {
                        var post=Box(walls,"Pavilion post",new Vector3(sx*(width*.5f-.12f),wallBase+wallHeight*.5f,sz*(depth*.5f-.12f)),new Vector3(.24f,wallHeight,.24f),timberMaterial);
                        post.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Support;
                    }
                }
                else
                {
                Wall("West",new Vector3(-width/2,wallBase+wallHeight/2,0),new Vector3(wallThickness,wallHeight,depth),CutAxis.X);
                Wall("East",new Vector3(width/2,wallBase+wallHeight/2,0),new Vector3(wallThickness,wallHeight,depth),CutAxis.X);
                Wall("North",new Vector3(0,wallBase+wallHeight/2,depth/2),new Vector3(width+wallThickness,wallHeight,wallThickness),CutAxis.Z);
                Wall("South",new Vector3(0,wallBase+wallHeight/2,-depth/2),new Vector3(width+wallThickness,wallHeight,wallThickness),CutAxis.Z);
                }
            }
        }
        public void Sync(HouseBlockNode node)
        {
            MaterialState=node;
            if(RoofShape==BuildingPartKind.AdjustableRidgeRoof)sideEave=node.ridgeOverhang;
            SetFootprint(node.footprint);
            SelectedRoofMaterial=Definition?Definition.RoofMaterial(node.roofMaterialId):null;
            BalconyExtension=node.frontEave;
            ConeHeightMultiplier=node.coneHeightMultiplier;
            RidgeFrontInset=node.frontEave;RidgeBackInset=node.backEave;
            EnsureWalls();
            SyncFinishes(node);
            float inverseY=1f/Mathf.Max(.0001f,Mathf.Abs(transform.lossyScale.y));
            if(floor)floor.localPosition=Vector3.up*(wallBase+.1f*inverseY-floor.localScale.y*.5f);
            if(ceiling)ceiling.localPosition=Vector3.up*(wallBase+wallHeight-.2f*inverseY+ceiling.localScale.y*.5f);
        }
        Transform Child(string label){var t=new GameObject(label).transform;t.SetParent(transform,false);return t;}
        void Wall(string label,Vector3 position,Vector3 size,CutAxis axis){var go=Box(walls,label,position,size,wallMaterial);go.AddComponent<RuntimeCutSurface>().axis=axis;var part=go.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Wall;part.outwardNormal=axis==CutAxis.X?Vector3.right*Mathf.Sign(position.x):Vector3.forward*Mathf.Sign(position.z);}
        static GameObject Box(Transform parent,string label,Vector3 position,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;return go;
        }
    }
}
