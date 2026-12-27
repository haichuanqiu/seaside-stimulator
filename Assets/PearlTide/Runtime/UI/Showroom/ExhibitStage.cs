using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // One reusable station in open water. The same placement commands as the
    // handbook build the actual objects, including procedural parts and sockets.
    internal sealed class ExhibitStage
    {
        readonly IslandBuildingEditor editor;
        readonly Transform fixtures;
        readonly Material timber, wall, boards;
        readonly Vector3 origin;
        readonly List<string> subjects = new();
        const float Deck = WalkWater.DeckFreeboard;
        public string Primary => subjects.FirstOrDefault();
        public Bounds Bounds { get; private set; }
        public Vector3 Spawn { get; private set; }
        Vector3 facing;
        bool lowSeat;
        public Quaternion Approach(bool thirdPerson) => Quaternion.LookRotation(facing,Vector3.up) *
            Quaternion.Euler(lowSeat ? (thirdPerson ? 52 : 43) : 16, lowSeat && thirdPerson ? -17 : 0, 0);
        public bool IsVine { get; private set; }
        public bool IsGroup => subjects.Count > 1;
        public bool HasSubject => Primary != null && editor.objects.ContainsKey(Primary);
        public GodViewMarker Marker => Root()?.GetComponentInChildren<GodViewMarker>();
        bool wet;
        public bool IsCourt {get;private set;}

        public ExhibitStage(IslandBuildingEditor editor, Transform fixtures, Material timber, Material wall, Material boards)
        {
            this.editor = editor;
            this.fixtures = fixtures;
            this.timber = timber;
            this.wall = wall;
            this.boards = boards;
            var dock = editor.Presets.OfType<ArrivalDockDefinition>().FirstOrDefault();
            var world = IslandController.Instance.world;
            var center = world.EnvironmentTransform.TransformPoint(world.CurrentIsland.viewTarget);
            origin = new Vector3(center.x, WalkWater.MeanSeaLevel, center.z);
            for (int r = 80; r <= 240; r += 20)
            {
                Vector3 spot = origin + Vector3.back * r;
                if (!dock || dock.CheckSite(world,spot,0,out _)) { origin = spot; break; }
            }
            fixtures.position = origin;
        }

        static bool Vine(BuildingDefinition d) => d is BuildingItemDefinition item && item.Includes<ClimbingVinePart>();
        static bool Sea(BuildingDefinition d) => d.AllowsWaterPlacement || d.SubmergedPlacement ||
            d is ArrivalDockDefinition or YachtDefinition or WaterSlideDefinition or UnderwaterBuildingDefinition ||
            d.itemType is "swim-float" or "floating-tray" or "floating-flower" or "undersea-dining-preset";
        static bool OnWall(BuildingDefinition d) => d.HasTag("wall-mounted") || d.itemType is "window" or "door" or "glass-door";
        public static string Section(BuildingDefinition d)
        {
            if (Vine(d)) return "攀爬";
            if (d is HouseDefinition or HouseBlockDefinition) return "房屋";
            if (d is BoardwalkDefinition or BezierStairDefinition || d.itemType is "sea-platform" or "ladder") return "通行";
            if (OnWall(d)) return "门窗";
            if (Sea(d) || d.itemType is "pool" or "reef-rock") return "水景";
            if (d.itemType is "plant" or "garden-border" or "garden-tree" or "palm-tree") return "绿植";
            return "陈设";
        }

        // Only ordinary objects can share a display plinth. Don't group different
        // authored assemblies, attachment rigs or objects that require a waterline.
        static bool CutsDeck(BuildingDefinition d) => d is BuildingItemDefinition item && item.prefab &&
            item.prefab.GetComponent<RuntimeNegativeSpace>() is {cutSupportingDeck:true};

        public static bool CanCompare(BuildingDefinition d) =>
            d is BuildingItemDefinition item && item.prefab && !Vine(d) && !OnWall(d) &&
            !Sea(d) && !CutsDeck(d) && d.PlacementTool == null && !item.prefab.GetComponent<FurnishedBuildingPreset>() &&
            !string.IsNullOrEmpty(d.itemType) && d.itemType is not ("pool" or "ladder" or "sea-platform");

        void Box(string name, Vector3 point, Vector3 size, Material material)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(fixtures,false);
            block.transform.localPosition = point;
            block.transform.localScale = size;
            var renderer=block.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if(IsVine)renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Platform(Vector3 top, float w, float depth) =>
            Box("展示台",top-Vector3.up*.12f,new Vector3(w,.24f,depth),boards);

        SuspensionAnchor[] Supports(int count, Vector3 p)
        {
            if (count == 0) return null;
            float height = count == 1 ? 2.9f : 1.45f;
            var result = new SuspensionAnchor[count];
            for (int i=0; i<count; i++)
            {
                var point=p+Vector3.up*height+Vector3.right*((i-(count-1)*.5f)*3.8f);
                if(count>1)
                {
                    var basePoint=point-Vector3.up*height;
                    string pole=Place(editor.FindDefinition("wood-pole"),basePoint);
                    result[i]=new SuspensionAnchor{nodeId=pole,localPoint=Vector3.up*height,
                        fallback=point-p,worldPoint=point+origin};
                    continue;
                }
                result[i]=new SuspensionAnchor { fallback=point+origin, worldPoint=point+origin };
            }
            if(count==1)
            {
                Box("吊梁",p+new Vector3(0,height+.08f,0),new Vector3(3.4f,.16f,.2f),timber);
                foreach(int side in new[]{-1,1})
                    Box("梁柱",p+new Vector3(side*1.55f,height*.5f,0),new Vector3(.14f,height,.16f),timber);
            }
            return result;
        }

        string Place(BuildingDefinition d, Vector3 point)
        {
            if(d is HouseBlockDefinition block)
            {
                // Roofs, wall openings and pavilion posts are emitted by the house.
                var host=editor.GetComponent<HouseBuildingHandler>().houseDefinition;
                string id=Guid.NewGuid().ToString("N");
                var at=origin+point-Vector3.up*block.wallBase;
                editor.Session.Transaction("体块展示",()=>{
                    editor.Session.Execute("房屋容器",doc=>{
                        doc.nodes.Add(new HouseNode { id=id,definitionId=host.id,
                            transform=new NodeTransform {position=at} });
                        doc.nodes.Add(new HouseFloorNode {id=Guid.NewGuid().ToString("N"),parentId=id,
                            index=0,elevation=block.wallBase});
                    });
                    editor.Layout.Place(block,id,at,0,null);
                });
                return id;
            }
            var supports=Supports(d.PlacementTool?.RequiredSupports ?? 0,point);
            if (d.canCreateDirectly)
                return editor.Layout.Place(d,"",origin+point,0,supports);
            // Internal set pieces still need their authored parts, but must never
            // be unlocked for manual placement in the game.
            var item=(BuildingItemDefinition)d;
            var node=item.CreateNode();
            node.id=Guid.NewGuid().ToString("N");
            node.transform=new NodeTransform {position=origin+point};
            node.dimensions=item.PlacementDimensions;
            editor.Session.Execute("内部物件",doc=>doc.nodes.Add(node));
            return node.id;
        }

        public void Show(IReadOnlyList<BuildingDefinition> definitions,GalleryEntry entry)
        {
            foreach(Transform part in fixtures)
            {
                part.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(part.gameObject);
            }
            subjects.Clear();
            editor.SelectedId=null;
            editor.Session.Load(new BuildingDocument());
            var d=definitions[0];
            IsCourt=WorkshopForms.IsCourt(entry.Form);
            bool raised=BuildingLayoutCommands.HasRaisedDeck(d);
            wet=!IsCourt && Sea(d) && !raised;
            IsVine=Vine(d);
            var floor=Vector3.up*Deck;
            var item=wet || raised ? Vector3.zero : floor;
            string baseDeck="";
            if (d is CurtainFixtureDefinition fixture && fixture.curtainDrop>0)
                item.y+=Mathf.Max(0,fixture.curtainDrop-fixture.curtainRailCenter.y+.05f);
            if (definitions.Count>1)
            {
                float gap=Section(d)=="绿植" ? 6f : 4f;
                int columns=Mathf.Min(4,definitions.Count);
                int rows=(definitions.Count+columns-1)/columns;
                Platform(floor,columns*gap+2,rows*gap+2);
                editor.Session.Transaction("同类对照",()=>{
                    for(int i=0;i<definitions.Count;i++)
                        subjects.Add(Place(definitions[i],floor+new Vector3(i%columns-(columns-1)*.5f,0,i/columns-(rows-1)*.5f)*gap));
                });
            }
            else
            {
                if (d is WaterSlideDefinition) item=Vector3.up*.8f;
                else if(WorkshopForms.IsCourt(entry.Form))
                {
                    baseDeck=Place(editor.FindDefinition("sea-platform"),Vector3.zero);
                    item=floor;
                }
                else if (CutsDeck(d) || d.itemType is "pool" or "glass-floor" or "floor-space")
                {
                    // Demonstrate a recessed bath on the same cuttable deck as a net.
                if(d is BuildingItemDefinition fixtureItem && fixtureItem.prefab.GetComponent<SoakingBath>())
                    item=floor-Vector3.up*.23f;
                    Place(editor.FindDefinition("sea-platform"),Vector3.zero);
                }
                else if (d.itemType=="ladder") Platform(floor+Vector3.forward*2.05f,6,4);
                else if (d is BoardwalkDefinition path && path.curveKind==BezierPathKind.Offset)
                    Platform(floor,12,12);
                else if (!wet && d is not (HouseDefinition or BoardwalkDefinition or BezierStairDefinition) &&
                    d.itemType is not ("sea-platform" or "pool"))
                {
                    float width=d is HouseBlockDefinition ? 16f : 10f;
                    Platform(floor,width,width);
                }
                if (IsVine)
                {
                    Box("攀爬墙",floor+new Vector3(0,1.55f,.48f),new Vector3(4.8f,3.1f,.18f),wall);
                    Box("檐口",floor+new Vector3(0,3.16f,.05f),new Vector3(5.1f,.16f,1.3f),timber);
                    Box("攀爬柱",floor+new Vector3(.32f,1.55f,.16f),new Vector3(.16f,3.1f,.16f),timber);
                }
                if (d.itemType=="wall-lantern")
                {
                    item+=Vector3.up*1.65f;
                    Box("灯墙",floor+new Vector3(0,1.45f,.18f),new Vector3(3,2.9f,.16f),wall);
                }
                if(d is CurtainFixtureDefinition cloth && cloth.Includes<CurtainPart>())
                {
                    foreach(int end in new[]{-1,1})
                        Box("帘柱",floor+new Vector3(end*cloth.curtainRailWidth*.5f,cloth.curtainDrop*.5f+.07f,0),new Vector3(.145f,cloth.curtainDrop+.14f,.15f),timber);
                    Box("帘梁",floor+new Vector3(0,cloth.curtainDrop+.11f,0),new Vector3(cloth.curtainRailWidth+.18f,.19f,.18f),timber);
                }
                subjects.Add(entry.IsDinnerPlan ? editor.WorkshopFeature.SupperGroup(origin+item,0,"") :
                    entry.Form!=WorkshopForm.Default ? editor.Layout.Place(d,baseDeck,origin+item,0,null,form:entry.Form) :
                    Place(d,item));
            }
            if(d is BoardwalkDefinition {steppingSlabs:true})
                editor.Session.Execute("弧形汀步",doc=>{
                    var path=(BoardwalkNode)doc.Require(Primary);
                    path.curve.Adjustment=1.96f;
                    var points=path.curve.Points;
                    points.Clear();
                    foreach(var knot in new[]{new Vector3(-.8f,0,-5),new Vector3(.8f,0,-2),
                            new Vector3(.15f,0,.6f),new Vector3(-.85f,0,3),new Vector3(-.2f,0,5)})
                        points.Add(BoardwalkPointData.Free(knot));
                });
            if(IsVine && Root()?.GetComponentInChildren<ClimbingVine>() is {} vine &&
                vine.species!=VineSpecies.Bougainvillea)
            {
                var pot=vine.transform;
                var brush=new VineBrush(pot);
                editor.Session.Execute("攀爬示例",doc=>{
                    var data=((ItemNode)doc.Require(Primary)).RequirePart<ClimbingVinePart>();
                    data.seed=9127;
                    for(int i=0;i<7;i++)
                    {
                        brush.Set(pot.position+new Vector3(.16f*i,.65f+i*.29f,-.03f),Vector3.back,true,1.55f);
                        VineGrowth.Feed(pot,data,brush);
                    }
                });
            }
            editor.Session.ClearHistory();
            editor.RefreshNegativeSpaces();
            Physics.SyncTransforms();
            Reframe();
            var slide=Root()?.GetComponentInChildren<WalkSlide>();
            if(slide && slide.Configured && d is WaterSlideDefinition {withLanding:false})
            {
                var lip=slide.UsePosition;
                var dir=Vector3.ProjectOnPlane(slide.Direction,Vector3.up).normalized;
                Platform(lip-origin-dir*1.35f-Vector3.up*.08f,2.7f,2.7f);
            }
            Physics.SyncTransforms();
        }

        public void ClearPlant()
        {
            if(!HasSubject)return;
            editor.Session.Execute("重置幼苗",doc=>
                ((ItemNode)doc.Require(Primary)).RequirePart<ClimbingVinePart>().samples.Clear());
            editor.Session.ClearHistory();
        }

        GameObject Root() => HasSubject ? editor.objects[Primary] : null;

        public void Reframe()
        {
            var bounds=new Bounds(origin+Vector3.up*Deck,Vector3.one);
            bool first=true;
            var doc=editor.Session.Document;
            foreach(var pair in editor.objects)
            {
                if(!pair.Value || !subjects.Any(id=>id==pair.Key || doc.IsInside(pair.Key,id))) continue;
                foreach(var renderer in pair.Value.GetComponentsInChildren<Renderer>())
                {
                    if(!renderer.enabled || renderer is not (MeshRenderer or SkinnedMeshRenderer) ||
                       renderer.bounds.size.sqrMagnitude<.00001f || renderer.bounds.size.magnitude>100)continue;
                    if(first)bounds=renderer.bounds;
                    else bounds.Encapsulate(renderer.bounds);
                    first=false;
                }
            }
            if(first && Root()?.GetComponentInChildren<HouseBlockView>() is {} room && room.Definition)
            {
                var shape=room.Definition;
                bounds=new Bounds(origin+Vector3.up*(Deck+shape.wallHeight*.6f),
                    new Vector3(shape.width+1,shape.wallHeight*1.5f,shape.depth+1));
            }
            if(IsCourt)
            {
                var deck=Root().GetComponentInChildren<RuntimeCutSurface>().transform;
                var span=deck.lossyScale;
                bounds=new Bounds(deck.position+Vector3.up*.45f,new Vector3(span.x,1,span.z));
            }
            if(IsVine)bounds.Encapsulate(new Bounds(origin+new Vector3(0,Deck+1.65f,0),new Vector3(4.3f,3.4f,1)));
            if(Marker)bounds=new Bounds(Marker.transform.position,new Vector3(8,2,8));
            if(bounds.size.magnitude<.45f)bounds.Expand(.3f);
            Bounds=bounds;
            Spawn=origin+Vector3.up*(wet ? .04f : Deck+.06f)+Vector3.back*1.65f;
            facing=Vector3.forward;
            var facility=Root()?.GetComponentsInChildren<WalkFacility>().FirstOrDefault(f=>f.Configured);
            lowSeat=facility is WalkSeat;
            if(facility)
            {
                var dir=Vector3.ProjectOnPlane(facility.Direction,Vector3.up).normalized;
                if(dir.sqrMagnitude>.5f)
                {
                    facing=facility is WalkSlide ? dir : facility is WalkHammock ? Vector3.Cross(Vector3.up,dir) : -dir;
                    Spawn=facility.UsePosition-facing*1.25f;
                    if(facility is not WalkSlide) Spawn= new Vector3(Spawn.x,origin.y+(wet ? .05f : Deck+.05f),Spawn.z);
                }
            }
            else if(!wet && bounds.size.z>2 && !IsVine)
                Spawn=new Vector3(bounds.center.x,origin.y+Deck+.08f,bounds.min.z-1.1f);
            // Find actual walkable decking, not roof bounds or the empty water
            // outside a large preset. Start at the front and work toward its centre.
            if (!facility && !wet && !IsVine)
            {
                for(int i=0;i<=16;i++)
                {
                    var tryAt=Vector3.Lerp(Spawn,bounds.center,i/16f);
                    tryAt.y=origin.y+Deck+1.4f;
                    if(!Physics.Raycast(tryAt,Vector3.down,out var hit,Deck+1.5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                       hit.normal.y<.7f)continue;
                    Spawn=hit.point+Vector3.up*.06f;
                    break;
                }
            }
        }
    }
}
