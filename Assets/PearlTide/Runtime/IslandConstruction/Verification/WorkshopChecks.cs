#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PearlTide.Model.Buildings;
using PearlTide.Presentation.BuildingGeometry;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PearlTide.Presentation
{
    public static class WorkshopChecks
    {
        static void Check(bool success, string message)
        {
            if (!success) throw new InvalidOperationException(message);
        }

        static void VerifyForms()
        {
            var catalog=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            foreach(WorkshopForm form in Enum.GetValues(typeof(WorkshopForm)))
            {
                if(form==WorkshopForm.Default)continue;
                var session=new BuildingSession(new BuildingDocument(),_=>true);
                bool slide=form is WorkshopForm.Run or WorkshopForm.Bend;
                string child=null;
                session.Execute("Preset",doc=>{
                    if(slide)
                    {
                        doc.nodes.Add(new SlideNode{id="custom"});
                        WorkshopForms.Apply(doc,"custom",form);
                        return;
                    }
                    var parent=((BuildingItemDefinition)catalog.FindDefinition("sea-platform")).CreateNode();
                    parent.id="custom";
                    doc.nodes.Add(parent);
                    child=SunkenTerrace.Add(doc,catalog.FindDefinition,form,"custom",Vector3.up*.24f,0);
                });
                if(slide)Check(((SlideNode)session.Document.Require("custom")).path.GetControlPoints().Length==(form==WorkshopForm.Run?4:7),"Slide controls");
                else Check(session.Document.PlatformDescendants("custom").Single().id==child &&
                    session.Document.Children(child).OfType<BezierStairNode>().Count()==1 &&
                    session.Document.Children(child).OfType<ItemNode>().Count(n=>n.Has<FurniturePathPart>())>=3 &&
                    session.Document.Children(child).Any(n=>n.AssetId=="teak-coffee-table") &&
                    !session.Document.nodes.Any(n=>n.HasPart<PoolPart>()),"Furnished child deck");
                session.Undo();
                Check(session.Document.nodes.Count==0,"Preset undo");
            }
        }
        static void VerifyVineSurfaces(Transform preview)
        {
            Transform Child(string name, Transform parent, float z = 0)
            {
                var child = new GameObject(name).transform;
                child.SetParent(parent, false);
                child.localPosition = Vector3.forward * z;
                return child;
            }

            var pot = Child("Vine", preview);
            var brush = new VineBrush(pot);
            var frame = Child("Frame", preview);
            var wall = Child("Wall", frame, 1.2f).gameObject.AddComponent<BoxCollider>();
            var hinge = Child("Hinge", frame, .45f);
            var leaf = Child("Panel", hinge).gameObject.AddComponent<BoxCollider>();
            wall.size = leaf.size = new Vector3(5, 5, .1f);
            var door = frame.gameObject.AddComponent<WalkDoor>();
            door.panels = new[] { hinge };
            door.enabled = false;
            Physics.SyncTransforms();

            var start = pot.TransformPoint(ClimbingVine.Bud);
            brush.Set(start, Vector3.back, true);
            Check(brush.Support(wall) && !brush.Support(leaf), "Fixed frame and idle door");
            Check(!brush.Probe(start, Vector3.forward, 2, out _) &&
                !brush.Contains(start + Vector3.forward), "Moving panel must occlude the wall");
            var vine = new ClimbingVinePart { seed = 82 };
            VineGrowth.Feed(pot, vine, brush);
            Check(vine.samples.All(s => s.mode == ClimbingVinePart.Mode.Seed ||
                s.mode == ClimbingVinePart.Mode.Hang), "Vine climbed an idle door");

            hinge.gameObject.SetActive(false);
            Physics.SyncTransforms();
            brush.BeginQuery();
            Check(brush.Probe(start, Vector3.forward, 2, out var hit) && hit.collider == wall &&
                brush.Contains(start + Vector3.forward), "Wall exposed after door opens");
            vine = new ClimbingVinePart { seed = 82 };
            VineGrowth.Feed(pot, vine, brush);
            Check(vine.samples.Any(s => s.mode == ClimbingVinePart.Mode.Climb), "Exposed wall should support a vine");
            frame.gameObject.AddComponent<MovingSurface>();
            brush.BeginQuery();
            Check(!brush.Support(wall) && brush.Blocks(wall), "Moving parent overrides fixed child");
        }

        public static void VerifyShoals()
        {
            var catalog=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var gallery=Resources.Load<WorkshopCatalog>("PearlTide/WorkshopCatalog");
            var definitions=catalog.Creatable.OfType<ShoalDefinition>().ToArray();
            Check(definitions.Length==3 && definitions.Select(d=>d.species).Distinct().Count()==3,"School definitions");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            Vector3 origin=new Vector3(3024,WalkWater.MeanSeaLevel,3392);
            var root=new GameObject("Shoal collision tests");
            BoxCollider Obstacle(string name,Vector3 offset,Vector3 size)
            {
                var part=new GameObject(name);
                part.transform.SetParent(root.transform);
                part.transform.position=origin+offset;
                var box=part.AddComponent<BoxCollider>();
                box.size=size;
                return box;
            }
            try
            {
                var bed=Obstacle("Sea floor",new Vector3(0,-4,0),new Vector3(20,1,20));
                var wall=Obstacle("Thin wall",new Vector3(2,-2,0),new Vector3(.04f,6,20));
                var post=Obstacle("Post",new Vector3(-1.7f,-2,1),new Vector3(.16f,6,.16f));
                var dry=Obstacle("Dry volume",new Vector3(0,-2,-3),new Vector3(4,6,1));
                dry.isTrigger=true;
                dry.gameObject.AddComponent<WalkDryVolume>();
                Physics.SyncTransforms();
                Check(ShoalWater.CanPlace(scene,origin) && !ShoalWater.CanPlace(scene,post.transform.position) &&
                    !ShoalWater.CanPlace(scene,dry.transform.position),"Release point validation");
                Check(ShoalPlacement.Pose(new Ray(origin+Vector3.up*12,Vector3.down),default,root,out var hit) &&
                    Vector3.Distance(hit,origin)<.01f,"Sea cursor");
                var water=new ShoalWater(scene,origin);
                while(!water.Ready)water.Bake(192);
                var route=new ShoalRoute(water,44);
                var limits=new Bounds(origin-Vector3.up,Vector3.zero);
                var blockers=new[]{bed.bounds,wall.bounds,post.bounds,dry.bounds};
                for(int tick=0;tick<3000;tick++)
                {
                    route.Move(.05f);
                    for(int j=0;j<9;j++)
                    {
                        var p=route.Fish(j,tick*.05f,out _);
                        limits.Encapsulate(p);
                        Check(p.y<origin.y-.3f && p.x<wall.bounds.min.x,"Escaped sea or crossed wall");
                        foreach(var box in blockers)Check(box.SqrDistance(p)>.3f*.3f,"Clipped obstacle");
                    }
                }
                Check(limits.size.x>2 && limits.size.y>.6f && limits.size.z>2,"No roaming");
                foreach(var def in definitions)
                {
                    Check(def.icon && def.prefab.GetComponent<ShoalSwimmer>() && gallery.categories.Any(g=>
                        g.islandItems.Contains(def.id) && g.filters.Any(f=>f.label=="鱼群" && f.items.Contains(def.id))),"Missing school card");
                    var session=new BuildingSession(new BuildingDocument(),_=>true);
                    var layout=new BuildingLayoutCommands(session,null,_=>true,null,null,catalog.FindDefinition);
                    var id=layout.Place(def,"",origin,0,null);
                    Check(session.Document.Require(id) is ItemNode placed && placed.itemId==def.id,"School layout");
                    session.Undo();
                    Check(session.Document.Find(id)==null,"School undo");
                    session.Redo();
                    Check(session.Document.Find(id)!=null,"School redo");
                }
                Debug.Log("SHOAL verified 27000 positions, range "+limits.size+"; placement, undo and redo");
            }
            finally {Object.DestroyImmediate(root);}
        }

        public static void VerifyRoomAttachments()
        {
            var catalog=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var rooms=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/HouseBlockCatalog.asset");
            var gallery=Resources.Load<WorkshopCatalog>("PearlTide/WorkshopCatalog");
            BuildingDefinition Lookup(string id)=>catalog.FindDefinition(id)??rooms.FindDefinition(id);
            var fabrics=catalog.Creatable.OfType<CurtainFixtureDefinition>().Where(c=>c.Includes<CurtainPart>()).ToArray();
            Check(fabrics.Length>=4,"Curtain fixture catalog");
            foreach(var fabric in fabrics)
                Check(gallery.categories.Any(c=>c.islandItems.Contains(fabric.id) && c.filters.Any(f=>f.items.Contains(fabric.id))),fabric.id+" missing from tray");
            foreach(var room in rooms.items.OfType<HouseBlockDefinition>())
            {
                if(room.LevelPavilion || room.flatRoof)
                    Check(room.RoofMaterial("clay")?.id!="clay" && room.roofMaterials.All(room.SupportsRoof),room.id+" roof choices");
                if(room.LevelPavilion || room.flatRoof)
                {
                    var flat=new HouseBlockNode {roofMaterialId="wood"};
                    room.ApplyFinishDefaults(flat,new(){{HouseBlockNode.RoofSlot,"clay"},{"color."+HouseBlockNode.RoofSlot,"ffffff"}});
                    Check(flat.roofMaterialId=="wood" && !flat.surfaceColors.ContainsKey(HouseBlockNode.RoofSlot),"Slope choice leaked into flat roof");
                    room.ApplyFinishDefaults(flat,new(){{room.FinishDefaultKey(HouseBlockNode.RoofSlot),"limestone"}});
                    Check(flat.roofMaterialId=="limestone","Flat roof scope");
                }
                if(!room.openPavilion)continue;
                var block=new HouseBlockNode{id="bay",parentId="house",definitionId=room.id,dimensions=new Vector3(1.3f,.9f,1.1f)};
                block.transform.yaw=37;
                var doc=new BuildingDocument();
                doc.nodes.Add(new HouseNode{id="house",definitionId="sea-house"});
                doc.nodes.Add(new HouseFloorNode{id="floor",parentId="house",index=0,elevation=block.GroundY});
                doc.nodes.Add(block);
                var session=new BuildingSession(doc,_=>true);
                var layout=new BuildingLayoutCommands(session,null,_=>true,null,null,Lookup);
                for(int i=0;i<fabrics.Length;i++)
                {
                    var cloth=fabrics[i];
                    var normal=Quaternion.Euler(0,37+90*i,0)*Vector3.forward;
                    var ray=new Ray(block.GroundPosition+Vector3.up+normal*12,-normal);
                    Check(layout.Curtains.Aim(ray,default,cloth,"floor",out var fit) && fit.side==i%4,cloth.id+" opening");
                    var id=layout.Place(cloth,fit.parent,fit.position,fit.yaw,null,fit.size);
                    var placed=(ItemNode)session.Document.Require(id);
                    var part=placed.RequirePart<CurtainPart>();
                    Check(placed.parentId=="floor" && part.windowId==block.id && part.baySide==i%4 &&
                        placed.dimensions==fit.size && placed.transform.position==fit.position,cloth.id+" placement");
                    var win=catalog.Find("villa-window").CreateNode();
                    win.id="testwindow";win.parentId="floor";
                    layout.Curtains.FitCurtain(placed,win);
                    Check(part.windowId==win.id && part.baySide==-1,cloth.id+" window");
                    fit.Apply(placed);
                }
                if(room.pavilionRise>0 && room.roofShape==BuildingPartKind.AdjustableRidgeRoof)
                {
                    var live=(HouseBlockNode)session.Document.Require(block.id);
                    live.leftExtension=live.rightExtension=1.6f;
                    live.footprint=new[]{new Vector2(-.5f,-.5f),new Vector2(0,-.5f),new Vector2(.5f,-.5f),new Vector2(.5f,.5f),new Vector2(-.5f,.5f)};
                    foreach(int sign in new[]{-1,1})
                    {
                        var normal=Quaternion.Euler(0,37,0)*Vector3.right*sign;
                        var ray=new Ray(live.GroundPosition+Vector3.up+normal*18,-normal);
                        Check(layout.Curtains.Aim(ray,default,fabrics[0],"floor",out var fit) &&
                            fit.side==(sign<0?4:7),"Outer wing posts");
                    }
                }
                var candidate=session.Document.Copy();
                ((HouseBlockNode)candidate.Require(block.id)).dimensions*=1.2f;
                layout.Curtains.ResolveCurtains(candidate);
                foreach(var item in candidate.nodes.OfType<ItemNode>())
                    Check(item.dimensions.x>((ItemNode)session.Document.Require(item.id)).dimensions.x,"Rail must follow post spacing");
                session.Delete("bay");
                Check(session.Document.nodes.OfType<ItemNode>().All(it=>it.RequirePart<CurtainPart>().windowId==null),"Removed host");
            }
        }

        public static void VerifyCoast(Transform preview)
        {
            VerifyRoomAttachments();
            // The baked-island fixture deactivates its root. Physics needs an active sibling.
            var fixture = new GameObject("Vine surface checks");
            try
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fixture, preview.gameObject.scene);
                VerifyVineSurfaces(fixture.transform);
            }
            finally { Object.DestroyImmediate(fixture); }
            VerifyCurvePresets();
            var blocks=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/HouseBlockCatalog.asset");
            foreach(var def in blocks.items.OfType<HouseBlockDefinition>().Where(d=>d.openPavilion || d.id=="house-block-veranda"))
            {
                var go=new GameObject(def.id);go.transform.SetParent(preview,false);
                var view=go.AddComponent<HouseBlockView>();
                view.BuildCore(def);
                var block=new HouseBlockNode{definitionId=def.id,leftExtension=.9f};
                view.Sync(block);
                if(def.openPavilion)
                {
                    Check(def.MaterialSlots().Any(s=>s.id=="post"),"Post material");
                    var pipeline=new BuildingGeometryPipeline();
                    var input=new BuildingInstance{Id="demo",LocalToWorld=Matrix4x4.identity,Parts=new[]{view.RoofParameters()}};
                    var result=pipeline.Update(new[]{input},Array.Empty<Opening>(),.1f);
                    var part=pipeline.Resolved.Parts.First();
                    var solver=new SurfaceMaterialPipeline();
                    foreach(var skin in def.roofMaterials)
                    {
                        var generated=solver.Apply(result,new Dictionary<string,string>{{part.Id,skin.generatorId}},new[]{part},pipeline.Core).Parts.First();
                        Check(generated.Surfaces.Any(s=>s.MaterialId.StartsWith("post:")) &&
                            generated.Surfaces.Any(s=>s.MaterialId.StartsWith("roof:")),def.id+" / "+skin.id);
                    }
                }
                else
                {
                    var spans=go.GetComponentsInChildren<BoxCollider>();
                    Check(spans.Count(c=>c.name=="Roof return")==1 && spans.Count(c=>c.name=="Wall return")==2 &&
                        spans.Where(c=>c.name=="Wall return" || c.name=="Roof return").All(c=>Mathf.Approximately(c.transform.localScale.x,.9f)),
                        "One pull extends the roof and both jambs together");
                    block.leftExtension=0;
                    view.Sync(block);
                    Check(!go.GetComponentsInChildren<BoxCollider>().Any(c=>c.name=="Roof return" || c.name=="Wall return"),
                        "Retract overhang and jambs");
                }
                Object.DestroyImmediate(go);
            }
            foreach(VineSpecies species in Enum.GetValues(typeof(VineSpecies)))
            {
                var pot=new ClimbingVinePart{seed=82};
                for(int i=0;i<8;i++)pot.samples.Add(new ClimbingVinePart.Sample{
                    parent=i-1,point=Vector3.up*(.4f+i*.18f),normal=Vector3.forward,foliage=3,mode=ClimbingVinePart.Mode.Climb});
                var builder=new VineGeometry();
                builder.Build(pot,null,null,default,species);
                Check(builder.changed.Count>0 && builder.changed.Values.Any(t=>!t.Empty),"Canopy "+species);
            }
        }

        public static void VerifyCurvePresets()
        {
            var size=new Vector2(6,4);
            foreach(var source in new[]{PlatformOutline.Rectangle(),PlatformOutline.Triangle(),PlatformOutline.OpenPath()})
            for(int form=0;form<(source.IsOpen?3:CurveTemplates.ClosedCount);form++)
            {
                string name="Curve preset "+source.sides.Length+"/"+form;
                var shape=CurveTemplates.Create(source,form,size);
                Check(shape.Valid(),name);
                var restored=shape.Copy();
                foreach(var side in restored.sides)
                for(int i=0;i<side.Count;i++)
                {
                    var p=side[i];
                    p.incoming=p.outgoing=Vector2.zero;
                    p.straightToNext=false;
                    side[i]=p;
                }
                restored.Refit(size);
                Check(PlatformOutline.SameShape(shape,restored),name+" hidden controls");
                for(int s=0;s<shape.sides.Length;s++)
                for(int i=0;i<shape.sides[s].Count;i++)
                {
                    var knot=shape.At(s,i);
                    restored.Move(s,i,knot.point+Vector2.one*.001f,size);
                    Check(restored.At(s,i).corner==knot.corner,name+" changed type on drag");
                    restored.Move(s,i,knot.point,size);
                    restored.ToggleCorner(s,i,size);
                    restored.ToggleCorner(s,i,size);
                    Check(PlatformOutline.SameShape(shape,restored),name+" changed after edit");
                }
            }
            foreach(var shape in HouseOutlinePreset.Shapes)
                Check(HouseFootprint.Valid(shape.Fit(HouseFootprint.Rectangle)),"Room outline "+shape.Name);
        }

        static void VerifyOpeningWalkways()
        {
            var asset=UnityEditor.AssetDatabase.LoadAssetAtPath<HouseDefinition>(
                "Assets/PearlTide/Runtime/SpecialItems/House/Structure/Definitions/reception-center.asset");
            var doc=new BuildingDocument();
            var assembly=HouseAssembly.Read(asset);
            var pose=new PearlTide.Model.WorldPose(new Vector3(6,0,-12),155f,1f);
            var id=assembly.PlaceLayout(doc,"",pose,out var main);
            var room=new GameObject("Opening lobby"){hideFlags=HideFlags.HideAndDontSave};
            try
            {
                ServiceBinding.Attach(room,doc.Require(id));
                var services=ShoreServicePoint.Collect(room);
                Check(BuildOpeningLesson.Next(services,out _)==ShoreRole.Pier &&
                    OpeningWalkways.Lobby(doc,services)?.id==id,"Registered lobby must lead to the walkway lesson");
            }
            finally { Object.DestroyImmediate(room); }
            var pair=OpeningWalkways.Planks(doc,(HouseNode)doc.Require(id));
            Check(pair.entrance?.id==main && pair.exit!=null && pair.exit.id!=main,
                "Rotated lobby keeps its shore and arrival entrances");
            var deck=new BoardwalkNode();
            deck.points[0].target=new PathAnchorReference{anchor="socket",pointId="entrance",targetId=pair.exit.id};
            Check(OpeningWalkways.OtherEnd(deck,id)==-1 && OpeningWalkways.OtherEnd(deck,main)==-1 &&
                OpeningWalkways.OtherEnd(deck,pair.exit.id)==deck.points.Count-1,"Only the selected plank owns its socket");
            deck.points.Reverse();
            Check(OpeningWalkways.OtherEnd(deck,pair.exit.id)==0,"Reverse endpoint connection");
        }

        public static void VerifyEntrancePaths()
        {
            var catalog=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var choices=catalog.Creatable.Where(d=>d.IsAvailable && BoardwalkBuildingHandler.CanStartAtSocket(d)).ToArray();
            foreach(var key in new[]{"boardwalk","boardwalk-open","garden-slabs"})
                Check(choices.Any(d=>d.id==key),"Missing entrance choice "+key);
            Check(choices.All(d=>d is BoardwalkDefinition {curveKind:BezierPathKind.Ribbon} && d.id!="flagstone-path"),
                "Only supported walkways can start at an entrance");
            var gallery=Resources.Load<WorkshopCatalog>("PearlTide/WorkshopCatalog");
            var roads=gallery.categories.Single(c=>c.islandItems.Contains("garden-slabs"));
            foreach(var label in new[]{"水上","陆上"})
                foreach(var road in choices)
                Check(roads.filters.Any(f=>f.label==label && f.items.Contains(road.id)),"Missing road "+road.id+" in "+label);
            var land=new GameObject("Test sea floor");
            var socket=new GameObject("Elevated entrance");
            Mesh mesh=null;
            try
            {
                float sea=WalkWater.MeanSeaLevel;
                land.transform.position=new Vector3(0,sea-3,0);
                socket.transform.position=new Vector3(3412,WalkWater.DeckLevel+.45f,3002);
                var hill=land.AddComponent<BoxCollider>();
                hill.center=new Vector3(3412,4.5f,3005);
                hill.size=new Vector3(6,1,2.5f);
                var aim = new Vector3(3412, sea+2, 3005);
                var ray = new Ray(aim+new Vector3(0,4,-8),new Vector3(0,-1,2));
                var obstruction = socket.AddComponent<BoxCollider>();
                obstruction.center = aim+new Vector3(0,.75f,-1.5f)-socket.transform.position;
                obstruction.size = new Vector3(2,.1f,1);
                obstruction.enabled = false;
                Physics.SyncTransforms();
                foreach(var card in choices.Cast<BoardwalkDefinition>())
                {
                    var doc=new BuildingDocument();
                    var path=new BoardwalkNode{id="test",definitionId=card.Deck.id};
                    doc.nodes.Add(path);
                    path.transform.position=new Vector3(3412,WalkWater.DeckLevel-card.Deck.TopHeight*1.25f,3002);
                    path.transform.scale=1.25f;
                    var resolver=new PathAnchorResolver(doc,(_,_)=>socket.transform,catalog.FindDefinition,land.transform);
                    Check(resolver.SupportsEntrance(path),"Reverse connection "+card.id);
                    Vector3 Project() => resolver.PlaceOnIsland(path,resolver.ProjectEndpoint(path,ray,path.transform.position));
                    var clear = Project();
                    obstruction.enabled = true;
                    Physics.SyncTransforms();
                    Check(Physics.Raycast(ray,out var firstHit) && firstHit.collider == obstruction,"Preview covers shore");
                    var landing = aim;
                    landing.y = path.transform.position.y;
                    Check(Vector3.Distance(clear,landing)<.005f && Vector3.Distance(Project(),clear)<.001f,
                        "Oblique placement keeps the authored grade behind preview "+card.id);
                    path.points[0].target=new PathAnchorReference{anchor="socket",pointId="entrance",targetId="house"};
                    var originalEnd = path.points[1].position;
                    path.points[1].position = (clear-path.transform.position)/path.transform.scale;
                    var placed = resolver.LocalPoints(path);
                    Check(Mathf.Abs(placed[1].y*path.transform.scale+path.transform.position.y-aim.y)<.005f,
                        "Handle follows the beach "+card.id);
                    var approach = resolver.SurfacePoint(path,placed,.25f);
                    Check(Mathf.Abs(approach.y*path.transform.scale+path.transform.position.y-
                        Mathf.Lerp(socket.transform.position.y-card.Deck.TopHeight*path.transform.scale,landing.y,.25f))<.005f,
                        "Shore lift must not raise the offshore span "+card.id);
                    path.points[1].position = originalEnd;
                    obstruction.enabled = false;
                    path.points[1].position=Vector3.forward*5;
                    var knots=resolver.LocalPoints(path);
                    Vector3 Top(float t)=>path.transform.position+path.transform.scale*
                        (resolver.SurfacePoint(path,knots,t)+Vector3.up*resolver.SurfaceHeight(path));
                    Check(Vector3.Distance(Top(0),socket.transform.position)<.001f,"Entrance height "+card.id);
                    Check(resolver.FollowsSurface(path) && Top(.5f).y>sea+1.9f,"Raised terrain "+card.id);
                    var edge=resolver.At(path,0,.5f,1);
                    Check(Mathf.Abs(edge.position.y-sea-2)<.005f,"Edge follows terrain "+card.id);
                    var fitted=new BoardwalkNode{id="hill-rail",definitionId="railing",
                        curve=new OffsetBezierPath{fittedToEdge=true,edgeHostId=path.id,edgeFrom=.2f,edgeTo=.8f},
                        transform=path.transform.Copy()};
                    for(int i=0;i<2;i++)fitted.points[i].position=Vector3.Lerp(knots[0],knots[1],.2f+.6f*i)+Vector3.up*resolver.SurfaceHeight(path);
                    Check(Mathf.Abs(resolver.Evaluate(fitted,.5f).y*path.transform.scale+path.transform.position.y-Top(.5f).y)<.001f,
                        "Clipped rail follows a raised path "+card.id);
                    hill.center+=Vector3.down*1.35f;
                    Physics.SyncTransforms();
                    resolver=new PathAnchorResolver(doc,(_,_)=>socket.transform,catalog.FindDefinition,land.transform);
                    path.points[0].target=null;
                    var beach = Project();
                    Check(Mathf.Abs(beach.y-path.transform.position.y)<.001f,"Cursor stays at deck height "+card.id);
                    knots=resolver.LocalPoints(path);
                    for(int sample=0;sample<=32;sample++)
                    {
                        float t=sample/32f;
                        Check(Mathf.Abs(Top(t).y-WalkWater.DeckLevel)<.001f,"Low shore lowered deck "+card.id);
                        var side=resolver.At(path,0,t,1);
                        Check(Mathf.Abs(side.position.y-path.transform.position.y)<.001f,"Low shore lowered edge "+card.id);
                    }
                    Check(Mathf.Abs(resolver.Evaluate(fitted,.5f).y*path.transform.scale+path.transform.position.y-Top(.5f).y)<.001f,
                        "Clipped rail stays above the beach "+card.id);
                    var raised=path.transform.position+Vector3.up*.2f+Vector3.forward*3;
                    Check(Mathf.Abs(resolver.PlaceOnIsland(path,raised).y-raised.y)<.001f,"Placement preserves higher deck "+card.id);
                    path.points[1].position+=Vector3.up*.2f;
                    knots=resolver.LocalPoints(path);
                    Check(Mathf.Abs(Top(.5f).y-WalkWater.DeckLevel-.1f*path.transform.scale)<.001f,
                        "Low beach preserves hand-edited slope "+card.id);
                    path.points[1].position=Vector3.forward*5;
                    path.points[0].target=new PathAnchorReference{anchor="socket",pointId="entrance",targetId="house"};
                    hill.enabled=false;
                    hill.center+=Vector3.up*1.35f;
                    resolver=new PathAnchorResolver(doc,(_,_)=>socket.transform,catalog.FindDefinition,land.transform);
                    knots=resolver.LocalPoints(path);

                    Check(Vector3.Distance(Project(),beach)<.001f,"Shallow beach and sea share drag plane "+card.id);
                    Check(Mathf.Abs(Top(1).y-WalkWater.DeckLevel)<.001f,"Free end at placed height");
                    path.points[1].position-=Vector3.up*.4f;
                    knots=resolver.LocalPoints(path);
                    Check(Mathf.Abs(Top(1).y-WalkWater.DeckLevel+.5f)<.001f,"Free end keeps authored elevation");
                    path.points[1].position=Vector3.forward*5;
                    knots=resolver.LocalPoints(path);
                    Check(Top(.5f).y>Top(1).y && Top(.5f).y<Top(0).y,"Landing grade "+card.id);
                    if(card.Deck.steppingSlabs)
                    {
                        mesh=FlagstonePathMesh.Build(path,knots,resolver,land.transform,out _,true);
                        Check(mesh.bounds.max.y*path.transform.scale>-.06f && mesh.bounds.min.y*path.transform.scale < -3.9f,
                            "Slab tread reaches landing and legs reach seabed");
                    }
                    var rail=new BoardwalkNode{id="test-rail",definitionId="railing",
                        curve=new OffsetBezierPath{fittedToEdge=true,edgeHostId=path.id},transform=path.transform.Copy()};
                    for(int i=0;i<2;i++)rail.points[i].position=knots[i]+Vector3.up*resolver.SurfaceHeight(path);
                    var railPoint=resolver.Evaluate(rail,.5f);
                    Check(Mathf.Abs(railPoint.y*path.transform.scale+path.transform.position.y-Top(.5f).y)<.005f,
                        "Side rail stays at the height of the raised path");
                    path.points.Reverse();
                    knots=resolver.LocalPoints(path);
                    Check(Vector3.Distance(Top(1),socket.transform.position)<.001f,"Reverse landing "+card.id);
                    hill.enabled=true;
                    Physics.SyncTransforms();
                }
                Debug.Log("ENTRANCE verified "+string.Join(", ",choices.Select(d=>d.id))+"; scaled landings, mesh, supports, reverse links and filters");
            }
            finally
            {
                if(mesh)Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(land);
                Object.DestroyImmediate(socket);
            }
        }

        public static void VerifySeaLevels()
        {
            var ids=UnityEditor.AssetDatabase.FindAssets("t:ArrivalIslandDefinition",new[]{"Assets/PearlTide"});
            Check(ids.Length>=4,"Missing island definitions");
            foreach(var id in ids)
            {
                var path=UnityEditor.AssetDatabase.GUIDToAssetPath(id);
                var island=UnityEditor.AssetDatabase.LoadAssetAtPath<ArrivalIslandDefinition>(path);
                var sea=island.environmentPrefab.GetComponentInChildren<IIslandSeaSurface>(true);
                Check(sea!=null && Mathf.Abs(sea.MeanSeaLevel)<.001f,island.name+" sea datum");
            }
            var catalog=UnityEditor.AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/PearlTide/Data/BuildingItemCatalog.asset");
            var doc=new BuildingDocument();
            var layout=new BuildingLayoutCommands(new BuildingSession(doc,_=>true),null,_=>true,null,null,catalog.FindDefinition);
            float Height(string id,float y,string parent="")=>
                layout.PlacementHeight(catalog.FindDefinition(id),parent,Vector3.up*y);
            float level=WalkWater.MeanSeaLevel;
            foreach(var id in new[]{"sea-house","sea-house-open","starter-cottage","reception-center","sea-platform","boardwalk-open","boardwalk","garden-slabs"})
            {
                var def=catalog.FindDefinition(id);
                Check(def && def.AllowsWaterPlacement,"Water placement "+id);
                float top=def is BoardwalkDefinition path ? path.Deck.TopHeight : .24f;
                float y=Height(id,level);
                Check(Mathf.Abs(y+top-WalkWater.DeckLevel)<.001f && Height(id,y)==y &&
                    Height(id,level+4)==level+4,"Deck height "+id);
            }
            Check(Height("arrival-dock",level+2)==level && Height("water-lotus",level)==level &&
                Height("undersea-platform",level-3)==level-3 && Height("sea-platform",level+.41f,"owner")==level+.41f,
                "Berth, float, underwater and attached heights");
            var ghost=new BoardwalkNode{id="ghost",definitionId="garden-slabs"};
            var local=new PathAnchorResolver(doc,null,catalog.FindDefinition,environment:null);
            Check(Mathf.Abs(local.Evaluate(ghost,.5f).y)<.001f,"Preview must not add deck height twice");
            Debug.Log("SEALEVEL verified "+ids.Length+" island seas, 8 deck placements, floating and submerged items");
        }

        public static void VerifyPlacement()
        {
            VerifySeaLevels();
            VerifyEntrancePaths();
            VerifyForms();
            VerifyOpeningWalkways();
            Check(IslandBuildingEditor.KeepsOrbitAnchor(new BoardwalkNode()) &&
                IslandBuildingEditor.KeepsOrbitAnchor(new BezierStairNode()) &&
                IslandBuildingEditor.KeepsOrbitAnchor(new ItemNode{itemId=ArrivalDockDefinition.ItemId}) &&
                !IslandBuildingEditor.KeepsOrbitAnchor(new HouseNode()),"Transport keeps the current work site");
            var lesson=Resources.Load<GameObject>("PearlTide/OpeningLesson");
            Check(lesson && lesson.transform.Find("Highlight") &&
                lesson.transform.Find("TutorialPointer") && lesson.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).All(g=>!g.raycastTarget),"Nonblocking opening lesson");
            ShoreService Service(ShoreRole role)=>new ShoreService(role,role.ToString(),Vector3.zero,0,Vector3.zero);
            var pier=Service(ShoreRole.Pier);
            var desk=Service(ShoreRole.Reception);
            var suite=Service(ShoreRole.Suite);
            Check(BuildOpeningLesson.Next(new[]{suite,desk},out int count)==ShoreRole.Pier && count==2 &&
                BuildOpeningLesson.Next(System.Array.Empty<ShoreService>(),out count)==ShoreRole.Reception && count==0 &&
                BuildOpeningLesson.Next(new[]{pier,pier},out count)==ShoreRole.Reception && count==1 &&
                BuildOpeningLesson.Next(new[]{pier,desk,suite},out count)==null && count==3,
                "Opening lesson handles out-of-order placement and counts unique roles");
            var session = new BuildingSession(new BuildingDocument(), _ => true);
            var item = new ItemNode { id = "test", itemId = "chair" };
            var original = session.StateId;
            var placement = new BuildWalkPlacementController((attachment, background, single) =>
            {
                Check(background && single == item, "Wrong append operation");
                throw new IOException("write failure");
            });
            string error = placement.CommitWalkEdit(session, original, () => session.AppendForSave(item),
                placingNewNodes: true, appendPlacement: true);
            Check(error == "write failure" && session.Document.Find(item.id) == null &&
                session.StateId == original && session.CanEditLeaf, "Failed placement must roll back");
            Check(!placement.SyncNewNodesOnly && placement.PlacementIds == null, "Stale placement state");
            session.AppendForSave(item);
            Check(placement.CommitWalkEdit(session, original, () => { }) != null &&
                session.PendingAppendId == item.id, "Second edit must preserve pending placement");
            session.RollbackAppend();
        }

        sealed class SampleGallery : IWorkshopGallery
        {
            public BuildingDefinition Item;
            public WorkshopCatalog.Category Hidden;
            public BuildingDefinition Second;
            public IEnumerable<GalleryEntry> Items(WorkshopCatalog.Category category, HouseFloorNode floor) =>
                Enumerable.Repeat(new GalleryEntry(Item), category==Hidden?0:14)
                    .Concat(Second && category!=Hidden?new[]{new GalleryEntry(Second)}:Array.Empty<GalleryEntry>());
            public void BindDrag(UnityEngine.UI.Button tile, UnityEngine.UI.ScrollRect scroll, GalleryEntry entry, bool replacing) { }
            public void Select(GalleryEntry entry, bool replace) { }
            public void Dispatch(Action action) => action();
        }

        public static void VerifyGallery(PortView source, WorkshopCatalog catalog, Transform preview)
        {
            // Bind a copy of the actual UI. Do not touch the scene's events or active state.
            var item = ScriptableObject.CreateInstance<BuildingItemDefinition>();
            var second=ScriptableObject.CreateInstance<BuildingItemDefinition>();
            var copy = Object.Instantiate(source, preview, false);
            try
            {
                Check(copy.gallery.transform.IsChildOf(copy.transform) && copy.itemScroll != source.itemScroll,
                    "External gallery binding");
                var sample=new SampleGallery { Item=item };
                var controller = new BuildGalleryController(sample);
                controller.BindGallery(copy, catalog);
                controller.ShowGallery();
                var tray = (RectTransform)copy.gallery.transform;
                var original = tray.sizeDelta;
                var viewport = copy.itemScroll.viewport.sizeDelta;
                copy.itemScroll.content.anchoredPosition = new Vector2(-144, 0);
                copy.itemScroll.onValueChanged.Invoke(Vector2.zero);
                Check(copy.itemKeys[0].text == "1" && copy.itemKeys[9].text == "0", "Scrolled shortcut labels");
                controller.ShowReplacements(new BuildingDefinition[] { item, item });
                Check(controller.IsReplacing && !copy.categories[0].gameObject.activeSelf &&
                    !copy.goods[2].gameObject.activeSelf, "Replacement strip");
                controller.ShowGallery();
                Check(!controller.IsReplacing && tray.sizeDelta == original && copy.itemScroll.viewport.sizeDelta == viewport &&
                    copy.categories[0].gameObject.activeSelf && copy.goods[2].gameObject.activeSelf &&
                    Mathf.Approximately(copy.itemScroll.content.anchoredPosition.x, -144), "Restore workshop strip");
                sample.Hidden=catalog.categories[0];
                controller.ShowGallery();
                Check(!copy.categories[0].gameObject.activeSelf && copy.goods[0].gameObject.activeSelf,
                    "Empty category falls back to available items");
                sample.Hidden=null;
                controller.ShowGallery();
                Check(copy.categories[0].gameObject.activeSelf,"Unlocked category returns");
                item.id=catalog.categories[0].filters[0].items[0];
                second.id=catalog.categories[0].filters[1].items[0];
                sample.Second=second;
                copy.categories[0].onClick.Invoke();
                controller.ShowGallery();
                var filter=copy.gallery.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                    .First(b=>b.gameObject.activeSelf && b.GetComponentInChildren<UnityEngine.UI.Text>(true)?.text=="全部");
                var font=Resources.Load<Font>("PearlTide/IslandChinese");
                Check(font && filter.GetComponentInChildren<UnityEngine.UI.Text>(true).font==font,
                    "Dynamic gallery filters need the bundled Chinese font");
                foreach(var category in catalog.categories)
                foreach(var entry in category.filters ?? Array.Empty<WorkshopCatalog.Filter>())
                    Check(entry.label.All(c=>font.HasCharacter(c)),"Missing gallery glyph: "+entry.label);
                var sub=(RectTransform)filter.transform;
                var main=(RectTransform)copy.categories[0].transform;
                var strip=copy.itemScroll.viewport;
                Check(main.anchoredPosition.y+main.sizeDelta.y*.5f<=tray.sizeDelta.y*.5f &&
                    main.anchoredPosition.x+main.sizeDelta.x*.5f<sub.anchoredPosition.x-sub.sizeDelta.x*.5f &&
                    main.anchoredPosition.x+main.sizeDelta.x*.5f<strip.anchoredPosition.x-strip.sizeDelta.x*strip.localScale.x*.5f &&
                    sub.anchoredPosition.y-sub.sizeDelta.y*.5f>strip.anchoredPosition.y+strip.sizeDelta.y*.5f,
                    "Category / filter / items must fit inside tray without overlap");
                item.id=ServiceBinding.CatalogId(ShoreRole.Pier);
                second.id=ServiceBinding.CatalogId(ShoreRole.Suite);
                controller.ShowGallery();
                var anchor=main.anchoredPosition;
                controller.ShowGallery(new HouseFloorNode{index=0});
                Check(anchor==main.anchoredPosition && filter.gameObject.activeSelf,"Same tray on floor");
                controller.ShowGallery();
                var dockFilter=controller.Locate(item.id,out string hint);
                Check(dockFilter && hint.Contains("其它"),"Find the dock filter");
                dockFilter.onClick.Invoke();
                controller.ShowGallery();
                Check(controller.Locate(item.id,out _)==copy.goods[0],"Find the dock tile");
                var roomFilter=controller.Locate(second.id,out hint);
                Check(roomFilter && roomFilter!=dockFilter && hint.Contains("水屋"),"Switch to the room filter");
                sample.Second=null;
                controller.ShowGallery();
                Check(tray.sizeDelta==original && !filter.gameObject.activeSelf,"Collapse empty filter row");
            }
            finally
            {
                Object.DestroyImmediate(second);
                Object.DestroyImmediate(copy.gameObject);
                Object.DestroyImmediate(item);
            }
        }
    }
}
#endif
