using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class BuildingArchitectureTests
    {
        [Test]
        public void ReceptionCenterInstancesKeepTheirOwnEntrancesFurnitureAndLights()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            var definition=(HouseDefinition)catalog.FindDefinition("reception-center");
            Assert.IsNotNull(definition.icon);
            var blocks=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
            var world=new BuildingWorldData(new[]{catalog,blocks},()=>System.Threading.Tasks.Task.CompletedTask);
            var assembly=HouseAssembly.Read(definition,world);
            var doc=new BuildingDocument();
            var pose=new WorldPose(new Vector3(12,2,30),90,1);
            var first=assembly.PlaceLayout(doc,"",WorldPose.Identity,out var a);
            var second=assembly.PlaceLayout(doc,"",pose,out var b);
            Assert.AreNotEqual(a,b);
            Assert.IsTrue(doc.IsInside(a,first) && doc.IsInside(b,second));
            Assert.Less(Vector3.Distance(pose.Point(assembly.parts.Single().position),doc.World(b).Position),.001f);
            var store=new BuildingStore(null,world.DefinitionExists);
            var restored=store.Decode(store.Encode(doc));
            foreach(var node in restored.nodes.Where(n=>n.AssetId!=null))
                Assert.IsTrue(world.Find(node.AssetId).AcceptsSavedNode(restored,node,world.Find),node.AssetId);
            foreach(var house in new[]{first,second})
            {
                var items=restored.nodes.OfType<ItemNode>().Where(n=>restored.IsInside(n.id,house)).ToArray();
                Assert.AreEqual(2,items.Count(n=>n.itemId=="house-entrance"));
                Assert.AreEqual(2,items.Count(n=>n.itemId=="rattan-pendant" &&
                    n.RequirePart<SuspensionPart>().ends.Single().nodeId==house));
                Assert.AreEqual(2,items.Count(n=>n.Has<FurniturePathPart>()));
                Assert.Greater(items.Single(n=>n.itemId=="reception-backdrop").dimensions.x,1);
                Assert.AreEqual("house-block-pavilion",restored.Children(house).OfType<HouseBlockNode>().Single().definitionId);
            }
        }

        [Test]
        public void SelectionUsesComposedResizeCapabilities()
        {
            var item = new ItemNode();
            Assert.AreEqual(HandleScaleMode.Uniform, SelectionTransformHandles.ModeFor(item));
            Assert.AreEqual(HandleScaleMode.Footprint, SelectionTransformHandles.ModeFor(item.AddPart(new PlatformPart())));
            Assert.AreEqual(HandleScaleMode.Footprint, SelectionTransformHandles.ModeFor(new ItemNode().AddPart(new PoolPart())));
            Assert.AreEqual(HandleScaleMode.Volume, SelectionTransformHandles.ModeFor(new HouseBlockNode()));
            Assert.AreEqual(HandleScaleMode.Wall, SelectionTransformHandles.ModeFor(item, true));
        }

        [Test]
        public void RotationDialUsesPivotAndPreservesFreeAngle()
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var pivot = new GameObject("Pivot");
                preview.AddSingleGO(pivot);
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                preview.AddSingleGO(cube);
                cube.transform.SetParent(pivot.transform, false);
                cube.transform.localPosition = Vector3.right * 3;
                var handles = pivot.AddComponent<SelectionTransformHandles>();
                var camera = preview.camera;
                camera.pixelRect = new Rect(0, 0, 1200, 800);
                camera.fieldOfView = 50;
                camera.transform.position = new Vector3(0, 10, -13);
                camera.transform.LookAt(Vector3.zero);
                var root = pivot.transform;
                root.rotation = Quaternion.Euler(0, 350, 0);
                handles.Refresh(camera, root, enableRotation: true);
                Vector2 center = camera.WorldToScreenPoint(root.position);
                float radius = camera.ScreenToWorldPoint(camera.WorldToScreenPoint(root.position) + Vector3.right * 88f).magnitude;
                Vector2 At(float degrees) => camera.WorldToScreenPoint(root.position +
                    Quaternion.AngleAxis(degrees, Vector3.up) * Vector3.forward * radius);
                void Check(float expected) => Assert.Less(Mathf.Abs(Mathf.DeltaAngle(expected, root.eulerAngles.y)), .01f);
                Assert.IsTrue(handles.Begin(At(0)) && handles.IsRotating);
                handles.Drag(At(22));
                Check(12);
                handles.Drag(At(22), true);
                Check(5);
                handles.Drag(At(22));
                Check(12);
                handles.Drag(At(90));
                handles.Drag(At(178));
                handles.Drag(At(182));
                Check(172);
                handles.Drag(center);
                handles.Drag(At(2));
                Check(172);
                handles.Drag(At(182));
                Check(172);
                handles.Drag(At(172));
                Check(162);
                Assert.AreEqual(Vector3.zero, root.position);
                handles.Cancel();
                Check(350);
            }
            finally { preview.Cleanup(); }
        }

        [TestCase(HandleScaleMode.Footprint, false)]
        [TestCase(HandleScaleMode.Volume, false)]
        [TestCase(HandleScaleMode.Volume, true)]
        [TestCase(HandleScaleMode.Wall, false)]
        [TestCase(HandleScaleMode.Uniform, false)]
        public void SelectionEdgesKeepOppositeSideFixed(HandleScaleMode mode, bool upper)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                preview.AddSingleGO(cube);
                var handles = cube.AddComponent<SelectionTransformHandles>();
                var root = cube.transform;
                root.rotation = Quaternion.Euler(0, 26, 0);
                var size = root.localScale = new Vector3(6, 3, 4);
                var camera = preview.camera;
                camera.pixelRect = new Rect(0, 0, 1200, 800);
                camera.fieldOfView = 50;
                camera.transform.position = root.rotation * new Vector3(4, 10, -13);
                camera.transform.LookAt(Vector3.zero);
                bool wall = mode == HandleScaleMode.Wall;
                float y = mode == HandleScaleMode.Volume ? (upper ? 1.5f : -1.5f) : wall ? 0 : .08f;
                foreach (int axis in new[] { 0, wall ? 1 : 2 })
                foreach (int sign in new[] { -1, 1 })
                {
                    handles.Refresh(camera, root, mode, enableRotation: !wall, revealOnApproach: true);
                    var unit = Vector3.zero;
                    unit[axis] = 1;
                    var outward = root.rotation * unit * sign;
                    var midpoint = Vector3.up * y + outward * (size[axis] * .5f);
                    bool hit = handles.Begin(camera.WorldToScreenPoint(midpoint));
                    Assert.AreEqual(mode != HandleScaleMode.Uniform, hit);
                    if (!hit) continue;
                    Assert.IsTrue(handles.Drag(camera.WorldToScreenPoint(midpoint + outward)));
                    Assert.Less(Vector3.Distance(size + unit, root.localScale), .001f);
                    Assert.Less(Vector3.Distance(outward * .5f, root.position), .001f);
                    handles.Cancel();
                    Assert.AreEqual(size, root.localScale);
                    Assert.AreEqual(Vector3.zero, root.position);
                }
            }
            finally { preview.Cleanup(); }
        }

        [TestCase("BlueBayLagoon")]
        [TestCase("CrescentEnvironment")]
        [TestCase("FireflyCoveEnvironment")]
        [TestCase("PostmarkEnvironment")]
        public void EnvironmentResolvesDiveAssets(string prefab)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/Environments/"+prefab+".prefab");
            var reef = new SerializedObject(root.GetComponentInChildren<IslandReefGardens>(true));
            var gardens = reef.FindProperty("coralGardens").objectReferenceValue as GameObject;
            Assert.IsNotNull(gardens);
            Assert.IsTrue(gardens.transform.Cast<Transform>().Any(t=>t.Find("Reef faces")));
            foreach (var key in new[] { "reefRocks","reefHeads","reefFans","reefFronds","fishSchools" })
            {
                var entries = reef.FindProperty(key);
                Assert.Greater(entries.arraySize,0,key);
                for (int i=0;i<entries.arraySize;i++)
                    Assert.IsNotNull(entries.GetArrayElementAtIndex(i).objectReferenceValue,key+" "+i);
            }
        }

        [Test]
        public void SavedItemUsesItsCurrentDefinitionLabel()
        {
            var layout = new BuildingDocument();
            layout.nodes.Add(new ItemNode { id = "chair-1", itemId = "chair",
                transform = new NodeTransform { position = new Vector3(1, 2, 3) } });
            var store = new BuildingStore("unused", id => id == "chair");
            var saved = store.Encode(layout);
            StringAssert.DoesNotContain("\"name\"", saved);
            var node = (ItemNode)store.DecodeSaved(saved).Require("chair-1");
            Assert.AreEqual(new Vector3(1, 2, 3), node.transform.position);
            var catalog = ScriptableObject.CreateInstance<BuildingItemCatalog>();
            var chair = ScriptableObject.CreateInstance<BuildingItemDefinition>();
            try
            {
                chair.id = "chair";
                chair.displayNameKey = "item.bed";
                catalog.Register(chair);
                var world = new BuildingWorldData(new[] { catalog }, null);
                Assert.AreEqual(GameText.Get("item.bed"), world.DisplayName(node));
                chair.displayNameKey = "item.bed-blue";
                Assert.AreEqual(GameText.Get("item.bed-blue"), world.DisplayName(node));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(chair);
                UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ValidationIndexesDoNotSurviveMutableCandidatesOrErrors()
        {
            var group=new GroupNode {id="group"};
            var item=new ItemNode {id="item",parentId="group",itemId="chair"};
            var doc=new BuildingDocument {nodes=new List<BuildingNode>{group,item}};
            doc.Validate(_=>true);
            item.parentId="";
            Assert.IsEmpty(doc.Children("group"));
            Assert.AreSame(item,doc.Children("").Single(n=>n.id=="item"));
            item.parentId="missing";
            Assert.Throws<InvalidOperationException>(()=>doc.Validate(_=>true));
            item.parentId="group";
            doc.nodes.Remove(item);
            Assert.IsNull(doc.Find("item"));
            Assert.IsEmpty(doc.Children("group"));
            doc.Validate(_=>true);
        }

        [Test]
        public void DiningPresetUsesAreaSelectionAndGroupMovement()
        {
            const string path = "Assets/CoralBayNext/Runtime/SpecialItems/UnderseaRestaurant/undersea-dining-preset.asset";
            var def = AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(path);
            var preset = def.prefab.GetComponent<FurnishedBuildingPreset>();
            var doc = new BuildingDocument();
            var place = typeof(FurnishedBuildingPreset).GetMethod("Place",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var id = (string)place.Invoke(preset,new object[] { doc,def,"",Vector3.zero,30f,null });
            var store = new BuildingStore("area-test",_=>true);
            doc = store.Decode(store.Encode(doc));
            var area = (AreaNode)doc.Require(id);
            var room = doc.ItemsIn(id).OfType<ItemNode>().Single(n=>n.itemId=="restaurant-vault");
            var passage=(ItemNode)doc.Require(room.Get<PassageLandingLink>().hostId);
            Assert.AreEqual(passage.parentId,area.parentId);
            Assert.AreEqual("lower",room.Get<PassageLandingLink>().key);
            Assert.AreEqual("restaurant-deck",passage.itemId);
            Assert.IsFalse(doc.IsInside(passage.id,id));
            Assert.AreEqual(1,doc.Children(passage.id).OfType<BezierStairNode>().Count());
            var soft = doc.Children(id).OfType<AreaLayerNode>().Single(layer=>layer.kind==AreaLayerKind.Interior);
            var furniture = doc.Children(soft.id).ToArray();
            Assert.AreEqual(18,furniture.Length);
            Assert.AreSame(area,AreaNode.Selection(doc,room));
            Assert.AreSame(room,AreaNode.Selection(doc,room,area.id));
            Assert.AreSame(area,AreaNode.Selection(doc,room,"another-area"));
            foreach (var item in furniture) Assert.AreSame(item,AreaNode.Selection(doc,item));
            var before = doc.ItemsIn(id).ToDictionary(n=>n.id,n=>n.transform.position);
            var delta = new Vector3(5,2,-3);
            doc.TransformGroup(id,doc.Center(id)+delta,0,1);
            foreach (var item in doc.ItemsIn(id))
                Assert.Less(Vector3.Distance(item.transform.position,before[item.id]+delta),.0001f);
        }

        [Test]
        public void PassageAndAreaCanBeCopiedAndRemovedIndependently()
        {
            var doc=new BuildingDocument();
            var passage=new ItemNode {id="passage",itemId="restaurant-deck"}.AddPart(new PassagePart());
            var area=new AreaNode {id="restaurant"};
            doc.nodes.Add(passage);
            doc.nodes.Add(area);
            var structure=area.AddLayer(doc,AreaLayerKind.Structure);
            area.AddLayer(doc,AreaLayerKind.Interior);
            area.AddLayer(doc,AreaLayerKind.Exterior);
            doc.nodes.Add(new ItemNode {id="room",parentId=structure.id,itemId="restaurant-vault"}.AddPart(
                new PassageLandingLink(passage.id,"lower")));
            var session=new BuildingSession(doc,_=>true);
            var copy=session.Duplicate(area.id);
            Assert.IsNull(session.Document.ItemsIn(copy).OfType<ItemNode>().Single().Get<PassageLandingLink>());
            session.Delete(passage.id);
            Assert.IsNull(((ItemNode)session.Document.Require("room")).Get<PassageLandingLink>());
            session.Undo();
            Assert.AreEqual("room",PassagePart.Occupant(session.Document,passage.id,"lower").id);
            session.Delete(area.id);
            Assert.IsNotNull(session.Document.Find(passage.id));
        }

        [TestCase("passage")]
        [TestCase("area")]
        [TestCase("path")]
        public void MovingAnyConnectedPartKeepsTheLandingAndAreaTogether(string moved)
        {
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            var def=catalog.Find("undersea-dining-preset");
            var preset=def.prefab.GetComponent<FurnishedBuildingPreset>();
            var doc=new BuildingDocument();
            var place=typeof(FurnishedBuildingPreset).GetMethod("Place",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var area=(string)place.Invoke(preset,new object[]{doc,def,"",Vector3.zero,30f,null});
            var room=doc.ItemsIn(area).OfType<ItemNode>().Single(n=>n.Get<PassageLandingLink>()!=null);
            string host=room.Get<PassageLandingLink>().hostId;
            var path=new BoardwalkNode {id="path",definitionId="boardwalk-open"};
            path.points[1].target=new PathAnchorReference {anchor="socket",targetId=host,pointId="passage-upper"};
            doc.nodes.Add(path);
            BuildingDefinition Definition(BuildingNode node)=>catalog.FindDefinition(node.AssetId);
            PassageConnections.Resolve(doc.Copy(),doc,Definition);
            var session=new BuildingSession(doc,_=>true);
            session.PreparingCommit+=candidate=>PassageConnections.Resolve(session.Document,candidate,Definition);
            var delta=new Vector3(2,-3,1);
            void Move(BuildingDocument candidate)
            {
                if (moved=="area") candidate.TransformGroup(area,candidate.Center(area)+delta,0,1);
                else
                {
                    string id=moved=="path"?path.id:host;
                    var pose=candidate.World(id);
                    candidate.SetWorld(id,new WorldPose(pose.Position+delta,pose.Yaw,pose.Scale));
                }
            }
            var preview=session.Document.Copy();
            Move(preview);
            PassageConnections.Resolve(session.Document,preview,Definition);
            session.Execute("Move",Move);
            foreach(var id in doc.ItemsIn(area).Select(item=>item.id).Append(host))
            {
                Assert.Less(Vector3.Distance(doc.World(id).Position+delta,preview.World(id).Position),.001f,id);
                Assert.Less(Vector3.Distance(preview.World(id).Position,session.Document.World(id).Position),.001f,id);
            }
            session.Undo();
            Assert.AreEqual(doc.World(host).Position,session.Document.World(host).Position);
        }

        [Test]
        public void PlatformSnapRangesEndAtStraightKnotsEvenAfterCurvingBothSides()
        {
            var type=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(
                "Assets/CoralBayNext/Runtime/SpecialItems/SeaPlatform/sea-platform.asset");
            var shape=PlatformOutline.Rectangle();
            shape.Split(0,0,.2f,true);
            shape.Split(0,0,.4f);
            shape.Split(0,2,.6f);
            var platform=type.Initialize(new ItemNode { id="deck", itemId=type.id });
            platform.RequirePart<PlatformPart>().shape=shape;
            var doc=new BuildingDocument { nodes={platform} };
            var store=new BuildingStore("unused",_=>true);
            var saved=store.Decode(store.Encode(doc));
            var edge=type.edgeProvider.Edges(saved,saved.Require(platform.id),type,null).Single(e=>e.Key=="side-0");
            CollectionAssert.AreEqual(new[]{new Vector2(0,.5f),new Vector2(.5f,1)},edge.Ranges);
            var old=PlatformOutline.Rectangle();
            Assert.AreEqual(.5f,shape.RemapFrom(old,0,.2f),.00001f);
            Assert.IsTrue(shape.TryRemove(0,2,new Vector2(12,8)));
            var joined=type.edgeProvider.Edges(doc,platform,type,null).Single(e=>e.Key=="side-0");
            CollectionAssert.AreEqual(new[]{new Vector2(0,1)},joined.Ranges);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RemovingPlatformCornerKeepsSurvivingEdgeKeysAndRoundTrips(int removed)
        {
            var shape=PlatformOutline.Rectangle();
            var size=new Vector2(12,8);
            Assert.IsTrue(shape.TryRemove(removed,0,size));
            Assert.AreEqual(3,shape.KnotCount);
            int previous=(removed+3)%4,next=(removed+1)%4;
            Assert.AreEqual(shape.At(next,0).point,shape.Evaluate(previous,0,1));
            Assert.IsFalse(shape.TryRemove(previous,0,size));

            var type=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(
                "Assets/CoralBayNext/Runtime/SpecialItems/SeaPlatform/sea-platform.asset");
            var deck=type.Initialize(new ItemNode { id="deck", itemId=type.id });
            deck.RequirePart<PlatformPart>().shape=shape;
            var doc=new BuildingDocument{nodes={deck}};
            var store=new BuildingStore("unused",_=>true);
            var saved=store.Decode(store.Encode(doc));
            var restored=(ItemNode)saved.Require(deck.id);
            Assert.IsTrue(PlatformOutline.SameShape(shape,restored.Get<OutlinePart>()?.shape));
            var edges=type.edgeProvider.Edges(saved,restored,type,null).Select(edge=>edge.Key).ToArray();
            CollectionAssert.AreEquivalent(Enumerable.Range(0,4).Where(i=>i!=removed).Select(i=>"side-"+i),edges);

            int inserted=shape.Split(previous,0,.5f);
            shape.Move(previous,inserted,shape.At(previous,inserted).point+new Vector2(.01f,.01f),size);
            Assert.IsTrue(shape.Valid());
            Assert.IsTrue(shape.TryRemove(previous,inserted,size));
        }
        [Test]
        public void FourKnotCurvedPlatformKeepsItsAuthoredKnotsAfterReload()
        {
            var shape=PlatformOutline.Rectangle();
            var knot=shape.sides[0][0];
            knot.outgoing.y-=.05f;
            shape.sides[0][0]=knot;
            var platform=new ItemNode {id="platform",itemId="undersea-platform"}.AddPart(new PlatformPart {shape=shape}).AddPart(new DryVolumePart());
            var area=new AreaNode { id="nook",presetId="lagoon-dining-nook" };
            var doc=new BuildingDocument { nodes={area,platform} };
            area.AddLayer(doc,AreaLayerKind.Structure);
            area.AddLayer(doc,AreaLayerKind.Interior);
            platform.parentId=area.AddLayer(doc,AreaLayerKind.Exterior).id;
            var store=new BuildingStore("outline-test",_=>true);
            var restored=(ItemNode)store.DecodeSaved(store.Encode(doc)).Require(platform.id);
            Assert.AreEqual(4,restored.Get<OutlinePart>()?.shape.sides.Sum(side=>side.Count));
            Assert.AreEqual(knot.outgoing,restored.Get<OutlinePart>()?.shape.At(0,0).outgoing);
        }

        [Test]
        public void RightPanelStackOrdersVisibleRowsAndUsesTheirCurrentHeight()
        {
            var canvas=new GameObject("Build Canvas",typeof(RectTransform),typeof(Canvas),typeof(BuildingRightPanelStack));
            try
            {
                var stack=canvas.GetComponent<BuildingRightPanelStack>();
                RectTransform Row(string name,BuildingPanelRow priority,int order=0)
                {
                    var row=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
                    row.SetParent(canvas.transform,false);
                    row.sizeDelta=new Vector2(250,48);
                    stack.Register(row,priority,order);
                    return row;
                }
                float Bottom(RectTransform row)=>row.TransformPoint(row.rect.min).y;
                float Top(RectTransform row)=>row.TransformPoint(row.rect.max).y;
                var second=Row("Selection",BuildingPanelRow.Inspector,2);
                var first=Row("Path",BuildingPanelRow.Inspector,1);
                var navigation=Row("Exterior",BuildingPanelRow.Navigation);
                var header=Row("Commands",BuildingPanelRow.Commands);
                stack.Arrange();
                Assert.Greater(Bottom(header),Top(navigation));
                Assert.Greater(Bottom(navigation),Top(first));
                Assert.Greater(Bottom(first),Top(second));
                float gap=Bottom(navigation)-Top(first);
                navigation.gameObject.SetActive(false);
                header.sizeDelta+=Vector2.up*30;
                stack.Arrange();
                Assert.AreEqual(gap,Bottom(header)-Top(first),.01f);
            }
            finally { UnityEngine.Object.DestroyImmediate(canvas); }
        }

        [Test]
        public void StairsAndBoardwalkShareAWiredPathEditor()
        {
            const string items = "Assets/CoralBayNext/Runtime/SpecialItems/";
            var stairs = AssetDatabase.LoadAssetAtPath<BezierStairDefinition>(items + "BezierStairs/bezier-stairs.asset");
            var deck = AssetDatabase.LoadAssetAtPath<BoardwalkDefinition>(items + "BoardwalkOpen/boardwalk-open.asset");
            Assert.AreSame(deck.editorUIPrefab, stairs.editorUIPrefab);
            var panel = stairs.editorUIPrefab as CurvePathEditorUI;
            Assert.IsNotNull(panel);
            var fields = new SerializedObject(panel).GetIterator();
            while (fields.NextVisible(true))
                if (fields.propertyType == SerializedPropertyType.ObjectReference)
                    Assert.IsNotNull(fields.objectReferenceValue, fields.propertyPath);
        }

        [Test]
        public void StairSpanInsertionPreservesTheCurveAndRoundTripsThroughTheLayout()
        {
            var stair = new BezierStairNode { id = "stairs" };
            var original = stair.path.GetControlPoints();
            var session = new BuildingSession(new BuildingDocument { nodes = { stair } }, _ => true);
            const float split = .37f;
            session.Execute("Insert knot", doc => ((BezierStairNode)doc.Require(stair.id)).path.SplitSpan(0,split));
            var store = new BuildingStore("unused", _ => true);
            var restored = (BezierStairNode)store.Decode(store.Encode(session.Document)).Require(stair.id);
            var controls = restored.path.GetControlPoints();
            Assert.AreEqual(7, controls.Length);
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f;
                var expected = BezierPath.EvaluateCubic(original[0],original[1],original[2],original[3],t);
                int k = t < split ? 0 : 3;
                float local = t < split ? t / split : (t - split) / (1f - split);
                var actual = BezierPath.EvaluateCubic(controls[k],controls[k+1],controls[k+2],controls[k+3],local);
                Assert.Less(Vector3.Distance(expected,actual),.00001f);
            }
            session.Undo();
            CollectionAssert.AreEqual(original,((BezierStairNode)session.Document.Require(stair.id)).path.GetControlPoints());
        }

        sealed class Handler : ISelectionEditor
        {
            public string NodeKind { get; }
            public string ContainerKind => null;
            public bool IsEditing => Bound != null;
            public BuildingNode Bound;
            public int Releases, Views;
            public Handler(string kind) { NodeKind = kind; }
            public void CreateView(BuildingNode node, GameObject root) => Views++;
            public void UpdateUI(BuildingNode selected, BuildingNode context) => Bound = context;
            public void ReleaseUI() { Bound = null; Releases++; }
            public void RefreshContext(BuildingNode selected, BuildingNode context) { }
            public void RefreshSelection(BuildingNode selected) { }
            public void RefreshActions(BuildingNode selected) { }
        }

        [Test]
        public void SelectingAChildKeepsItsParentContextAndReleasesOnlyUnusedEditors()
        {
            var groupEditor = new Handler("group");
            var itemEditor = new Handler("item");
            var other = new Handler("other");
            var editors = new BuildingEditorFactory<Handler>(new[] {groupEditor,itemEditor},other);
            var group = new GroupNode {id="g"};
            var item = new ItemNode {id="i",itemId="bed",parentId="g"};
            var doc = new BuildingDocument {nodes=new List<BuildingNode> {group,item}};
            Assert.IsFalse(editors.IsEditing);
            editors.CreateView(item,null);
            Assert.AreEqual(1,itemEditor.Views);
            Assert.IsNull(itemEditor.Bound);
            editors.Present(item,doc);
            Assert.AreSame(item,itemEditor.Bound);
            Assert.AreSame(group,groupEditor.Bound);
            editors.Present(group,doc);
            Assert.AreEqual(1,itemEditor.Releases);
            Assert.AreEqual(0,groupEditor.Releases);
            editors.Present(null,doc);
            Assert.AreEqual(1,groupEditor.Releases);
            Assert.IsFalse(editors.IsEditing);
        }

        [Test]
        public void ThousandsOfRegisteredTypesOnlyConstructTheRequestedEditor()
        {
            int count = 0;
            var factory = new BuildingEditorFactory<Handler>(Array.Empty<Handler>(),new Handler("item"));
            for (int i = 0; i < 10000; i++)
            {
                var kind = "type-" + i;
                factory.Register(kind,null,() => { count++; return new Handler(kind); });
            }
            Assert.IsTrue(factory.Registered("type-9999"));
            Assert.AreEqual(0,count);
            Assert.AreSame(factory.For("type-9999"),factory.For("type-9999"));
            Assert.AreEqual(1,count);
        }

        [Test]
        public void UnknownSavedTypeDropsItsChildrenAndKeepsTheOtherBranch()
        {
            const string json = @"{""version"":2,""documentId"":""partial-layout"",""nodes"":[
                {""type"":""group"",""id"":""keep"",""parentId"":""""},
                {""type"":""unknown-test-kind"",""id"":""unknown"",""parentId"":""""},
                {""type"":""group"",""id"":""child"",""parentId"":""unknown""}]}";
            var store = new BuildingStore("unused",_=>true,reportRecovery:_=>{});
            CollectionAssert.AreEqual(new[] {"keep"},store.DecodeSaved(json).nodes.Select(n=>n.id));
        }

        [Test]
        public void PaintedSeabedShadersCompileTheirForwardPasses()
        {
            const string folder="Assets/scenePreview/ReefIsles/MoonhookLagoon/";
            foreach(string file in new[]{"LagoonAlgaeGround.shader","LagoonAlgae.shader","BubbleTipAnemone.shader","LagoonAlgaeGlow.shader"})
            {
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(folder+file);
                Assert.IsNotNull(shader,file);
                var material=new Material(shader);
                try
                {
                    material.SetFloat("_PaintedMeadow",1);
                    ShaderUtil.CompilePass(material,0,true);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(shader),file);
                }
                finally { UnityEngine.Object.DestroyImmediate(material); }
            }
        }

        static Type GeometryType(string name)=>typeof(HouseBlockView).Assembly.GetType("CoralBayNext.Presentation.BuildingGeometry."+name,true);
        static object Make(string name,params (string field,object value)[] values)
        {
            var type=GeometryType(name);
            var node=Activator.CreateInstance(type);
            foreach(var (field,value) in values)type.GetField(field).SetValue(node,value);
            return node;
        }
        static Array Items(string name,params object[] values)
        {
            var array=Array.CreateInstance(GeometryType(name),values.Length);
            for(int i=0;i<values.Length;i++)array.SetValue(values[i],i);
            return array;
        }
        static object Read(object item,string name)=>item.GetType().GetField(name)?.GetValue(item) ??
            item.GetType().GetProperty(name).GetValue(item);

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void CeilingFrameSharesRidgeAndCutsRaftersAtSupports(int style)
        {
            var frame=Activator.CreateInstance(GeometryType("CeilingTimber+Frame"),true);
            var trace=frame.GetType().GetMethod("Trace");
            var patch=GeometryType("GeometryMath").GetMethod("Patch");
            var ceiling=Enum.Parse(GeometryType("SurfaceKind"),"Ceiling");
            // Two separate roof batches. Each slope is split diagonally into two patches.
            foreach(int sign in new[]{-1,1})
            {
                var a=new Vector3(0,4,-2);var b=new Vector3(0,4,2);
                var step=new Vector3(2*sign,-1,0);
                var n=new Vector3(-sign,-2,0).normalized;
                object Face(params Vector3[] points)=>patch.Invoke(null,new object[]{points,n,"wood","slope",1,ceiling});
                trace.Invoke(frame,new object[]{sign.ToString(),Items("PlanarSurface",Face(a,b,b+step),Face(a,b+step,a+step)),style});
            }
            frame.GetType().GetMethod("Connect").Invoke(frame,null);
            var lines=((System.Collections.IEnumerable)Read(frame,"lines")).Cast<object>().ToArray();
            var mains=lines.Where(l=>!(bool)Read(l,"rafter")).ToArray();
            Assert.AreEqual(7,mains.Length,"A shared ridge, two eaves and four verges");
            var ridge=mains.Single(l=>Mathf.Abs(((Vector3)Read(l,"a")).x)<.001f && Mathf.Abs(((Vector3)Read(l,"b")).x)<.001f);
            float half=(float)Read(ridge,"width")*.5f;
            foreach(var main in mains)
            foreach(string end in new[]{"start","finish"})
            {
                var joint=Read(main,end);
                var point=(Vector3)Read(joint,"point");
                var side=(Vector3)Read(joint,"left");
                Assert.IsTrue(mains.Where(other=>other!=main).SelectMany(other=>new[]{Read(other,"start"),Read(other,"finish")})
                    .Any(other=>point==(Vector3)Read(other,"point") && side==(Vector3)Read(other,"right")),"unmatched miter");
            }
            var rafters=lines.Where(l=>(bool)Read(l,"rafter")).ToArray();
            if(style!=1)Assert.IsNotEmpty(rafters);
            foreach(var rafter in rafters)
            foreach(string end in new[]{"start","finish"})
            {
                float x=Mathf.Abs(((Vector3)Read(Read(rafter,end),"point")).x);
                Assert.AreEqual(half,Mathf.Min(x,2-x),.001f,"rafter must stop at support face");
            }
        }

        [TestCase(false,0f)]
        [TestCase(true,0f)]
        [TestCase(false,.00002f)]
        [TestCase(true,.00002f)]
        public void JoinedSidingOnlyFramesActualCornersAndOpenings(bool window,float snapError)
        {
            object Room(string id,float x)=>Make("BuildingInstance",("Id",id),
                ("LocalToWorld",Matrix4x4.Translate(new Vector3(x,0,x>0?snapError:0))),
                ("CoreVolumes",Items("CoreVolumeParameters",Make("CoreVolumeParameters",
                    ("Center",Vector3.up*1.5f),("Size",new Vector3(4,3,4))))));
            var rooms=Items("BuildingInstance",Room("left",-2),Room("right",2));
            var cuts=window?Items("Opening",Make("Opening",("Id","window"),("LocalToWorld",Matrix4x4.identity),
                ("Center",new Vector3(0,1.5f,2)),("Size",new Vector3(1.2f,1,.3f)))):Items("Opening");
            var pipeline=Activator.CreateInstance(GeometryType("BuildingGeometryPipeline"));
            var result=pipeline.GetType().GetMethod("Update").Invoke(pipeline,new object[]{rooms,cuts,.1f,Items("Opening")});
            var exterior=(System.Collections.IEnumerable)Read(Read(result,"Walls"),"ExteriorWalls");
            var build=GeometryType("WallCladding").GetMethod("Build");
            var vertices=new List<Vector3>();
            foreach(var face in exterior)
            {
                var mesh=build.Invoke(null,new[]{Items("PlanarSurface",face),0,Read(pipeline,"Core")});
                var field=mesh.GetType().GetField("vertices",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                vertices.AddRange((List<Vector3>)field.GetValue(mesh));
            }
            Assert.IsTrue(vertices.Any(p=>p.z>2.18f && p.x>3.9f),"outside corner");
            Assert.IsFalse(vertices.Any(p=>p.z>2.16f && Mathf.Abs(p.x)<.45f),"false seam post");
            if(!window)return;
            Assert.IsFalse(vertices.Any(p=>p.z>2.09f && Mathf.Abs(p.x)<.59f && Mathf.Abs(p.y-1.5f)<.49f),"siding inside opening");
            foreach(int sign in new[]{-1,1})
                Assert.IsTrue(vertices.Any(p=>p.z>2.16f && Mathf.Abs(p.x-sign*.6f)<.001f),"missing jamb");
        }

        [TestCase("AdjustableRidgeRoof",false)]
        [TestCase("AdjustableRidgeRoof",true)]
        [TestCase("ConeRoof",true)]
        public void CeilingAndRoomAirMeetBelowTheWeatherSkin(string kind,bool vault)
        {
            var box=Make("CoreVolumeParameters",("Center",Vector3.up*1.5f),("Size",new Vector3(4,3,4)));
            var roof=Make("BuildingPartParameters",("Id","roof"),("Kind",Enum.Parse(GeometryType("BuildingPartKind"),kind)),
                ("Ceiling",Enum.Parse(GeometryType("CeilingSurface"),vault?"Vault":"Default")),
                ("Center",Vector3.up*3f),("Width",4.2f),("Length",5f),("WallWidth",4f),("WallLength",4f),("RidgeHeight",2f));
            var house=Make("BuildingInstance",("Id","house"),("LocalToWorld",Matrix4x4.identity),
                ("CoreVolumes",Items("CoreVolumeParameters",box)),("Parts",Items("BuildingPartParameters",roof)));
            var pipeline=Activator.CreateInstance(GeometryType("BuildingGeometryPipeline"));
            var result=pipeline.GetType().GetMethod("Update").Invoke(pipeline,
                new object[]{Items("BuildingInstance",house),Items("Opening"),.1f,Items("Opening")});
            IEnumerable<object> ListOf(object obj,string field)=>((System.Collections.IEnumerable)Read(obj,field)).Cast<object>();
            var faces=ListOf(ListOf(result,"Parts").Single(),"Surfaces");
            var skin=faces.Where(f=>Read(f,"Kind").ToString()=="Roof" && ((Vector3)Read(Read(f,"Plane"),"Normal")).y>0);
            var lining=faces.Concat(ListOf(Read(result,"FloorCeiling"),"Ceilings"))
                .Where(f=>Read(f,"Kind").ToString()=="Ceiling" && ((Vector3)Read(Read(f,"Plane"),"Normal")).y<0);
            IEnumerable<Vector3> Vertices(IEnumerable<object> surfaces)
            {
                var vector=GeometryType("GeometryMath").GetMethod("Vector");
                foreach(var face in surfaces)
                {
                    var plane=Read(face,"Plane");
                    var region=Read(face,"Region");
                    var paths=(System.Collections.IEnumerable)region.GetType().GetMethod("CopyPaths").Invoke(region,null);
                    foreach(System.Collections.IEnumerable path in paths)
                    foreach(var point in path)
                        yield return (Vector3)plane.GetType().GetMethod("Unproject").Invoke(plane,new[]{vector.Invoke(null,new[]{point})});
                }
            }
            float height=vault?4.8f:2.8f;
            Assert.AreEqual(5f,Vertices(skin).Max(v=>v.y),.001f);
            Assert.AreEqual(height,Vertices(lining).Max(v=>v.y),.001f);
            var air=Read(Read(pipeline,"Core"),"Interiors");
            bool AirAt(float y)
            {
                var plane=Activator.CreateInstance(GeometryType("PlaneData"),Vector3.up*y,Vector3.right,Vector3.forward,Vector3.up);
                var paths=air.GetType().GetMethod("StoreySection").Invoke(air,new[]{plane,0,0});
                return ((System.Collections.ICollection)paths).Count>0;
            }
            Assert.IsTrue(AirAt(height-.01f));
            Assert.IsFalse(AirAt(height+.01f));
            if(kind=="ConeRoof")return;
            var walls=Vertices(ListOf(Read(result,"Walls"),"InteriorWalls")).ToList();
            Assert.AreEqual(height,walls.Max(v=>v.y),.001f);
            Assert.AreEqual(vault?2.8f+2f*.1f/2.1f:2.8f,walls.Where(v=>Mathf.Abs(v.x-2)<.001f).Max(v=>v.y),.001f);
        }

        [Test]
        public void TaperedUpperFloorSoffitReachesTheLowerWallWithoutFillingTheStairOpening()
        {
            object Frame(int floor,float width,float crown)=>Make("BuildingPartParameters",
                ("Id","section-"+floor),("Kind",CoralBayNext.Presentation.BuildingGeometry.BuildingPartKind.TaperedRoom),
                ("FloorIndex",floor),("Center",Vector3.up*(floor*3f)),("Width",width),("WallWidth",crown),
                ("Length",4f),("WallLength",4f),("RidgeHeight",3f));
            var house=Make("BuildingInstance",("Id","house"),("LocalToWorld",Matrix4x4.identity),
                ("Parts",Items("BuildingPartParameters",Frame(0,4f,2f),Frame(1,2f,0f))));
            var stair=Make("Opening",("Id","stairs"),("LocalToWorld",Matrix4x4.identity),
                ("Center",Vector3.up*3f),("Size",Vector3.one));
            var pipeline=Activator.CreateInstance(GeometryType("BuildingGeometryPipeline"));
            var result=pipeline.GetType().GetMethod("Update").Invoke(pipeline,
                new object[]{Items("BuildingInstance",house),Items("Opening"),.1f,Items("Opening",stair)});
            var parts=((System.Collections.IEnumerable)Read(result,"Parts")).Cast<object>();
            var upper=parts.Single(part=>(string)Read(part,"PartId")=="house/section-1");
            var underside=((System.Collections.IEnumerable)Read(upper,"Surfaces")).Cast<object>()
                .Single(face=>(string)Read(face,"MaterialId")=="ceilingBelow:house/section-1");
            var plane=Read(underside,"Plane");
            var region=Read(underside,"Region");
            var paths=(System.Collections.IEnumerable)region.GetType().GetMethod("CopyPaths").Invoke(region,null);
            var point=GeometryType("GeometryMath").GetMethod("Point",new[]{typeof(Vector2)});
            bool Contains(Vector3 world)
            {
                var uv=plane.GetType().GetMethod("Project").Invoke(plane,new object[]{world});
                object p=point.Invoke(null,new[]{uv});
                Type clipper=paths.GetType().Assembly.GetType("Clipper2Lib.Clipper",true);
                var inside=clipper.GetMethods().Single(method=>method.Name=="PointInPolygon" &&
                    method.GetParameters()[0].ParameterType==p.GetType());
                return paths.Cast<object>().Count(path=>inside.Invoke(null,new[]{p,path}).ToString()=="IsInside")%2!=0;
            }
            Assert.IsTrue(Contains(new Vector3(1.005f,2.98f,0)));
            Assert.IsFalse(Contains(new Vector3(0,2.98f,0)));
        }

        [Test]
        public void RectangularWindowJambKeepsItsWidthAndDepthWhenResized()
        {
            var definition=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(
                "Assets/CoralBayNext/Runtime/SpecialItems/VillaWindow/villa-window.asset");
            var item=new GameObject("Window test");
            try
            {
                var model=UnityEngine.Object.Instantiate(definition.prefab,item.transform);
                var jamb=model.transform.Find("Right jamb");
                Vector3 stock=jamb.lossyScale;
                var profiles=typeof(IslandBuildingEditor).Assembly.GetType("CoralBayNext.Presentation.FixedBuildingProfiles",true);
                const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic;
                var attached=profiles.GetMethod("Attach",flags|System.Reflection.BindingFlags.Static)
                    .Invoke(null,new object[]{item.transform,definition});
                foreach(var size in new[]{new Vector3(2f,.75f,1.5f),Vector3.one*1.5f})
                {
                    item.transform.localScale=size;
                    profiles.GetMethod("Refresh",flags|System.Reflection.BindingFlags.Instance).Invoke(attached,null);
                    Assert.AreEqual(stock.x,jamb.lossyScale.x,.0001f);
                    Assert.AreEqual(stock.y*size.y,jamb.lossyScale.y,.0001f);
                    Assert.AreEqual(stock.z,jamb.lossyScale.z,.0001f);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(item); }
        }

        [Test]
        public void BezierWindowFrameKeepsItsWorldWidthAndDepthWhenResized()
        {
            var item=new GameObject("Shaped window test");
            try
            {
                var cutter=item.AddComponent<RuntimeNegativeSpace>();
                cutter.volume=item.AddComponent<BoxCollider>();
                var window=item.AddComponent<BezierWindow>();
                const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
                if(!item.transform.Find("Window frame"))typeof(BezierWindow).GetMethod("Awake",flags).Invoke(window,null);
                var pane=item.GetComponent<MeshFilter>();
                var frame=item.transform.Find("Window frame").GetComponent<MeshFilter>();
                foreach(var size in new[]{Vector3.one,new Vector3(2f,.6f,1.5f)})
                {
                    item.transform.localScale=size;
                    typeof(BezierWindow).GetMethod("RefreshFrame",flags).Invoke(window,new object[]{false});
                    Assert.Greater(frame.sharedMesh.vertexCount,0);
                    Assert.AreEqual(.0475f,(frame.sharedMesh.bounds.max.x-pane.sharedMesh.bounds.max.x)*size.x,.003f);
                    Assert.AreEqual(.22f,frame.sharedMesh.bounds.size.z*size.z,.0001f);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(item); }
        }

        [Test]
        public void PoolLadderStaysTheSameDistanceInsideTheCopingWhenResized()
        {
            var basin=new ItemNode {dimensions=new Vector3(2f,1f,.7f)};
            basin.transform.scale=1.5f;
            var ladder=new ItemNode();
            PoolAssembly.Fit(basin,ladder);
            Assert.AreEqual(3f*basin.dimensions.x*basin.transform.scale-.12f,ladder.transform.position.x,.0001f);
        }

        [Test]
        public void ReplacingHouseFinishKeepsItsChosenTint()
        {
            var block=new HouseBlockNode();
            block.surfaceColors[HouseBlockNode.FloorSlot]="C69D74";
            block.SetMaterial(HouseBlockNode.FloorSlot,"wood");
            Assert.AreEqual("C69D74",block.surfaceColors[HouseBlockNode.FloorSlot]);
        }

        [Test]
        public void ShapedWindowHasASmallAllowancePastTheWallEdge()
        {
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var window = new GameObject("Window cutter");
            window.SetActive(false);
            try
            {
                var surface = wall.AddComponent<RuntimeCutSurface>();
                wall.transform.localScale = new Vector3(4f,3f,1f);
                window.AddComponent<BezierWindow>();
                var cutter = window.AddComponent<RuntimeNegativeSpace>();
                cutter.volume = window.AddComponent<BoxCollider>();
                cutter.volume.size = new Vector3(3.2f, 2f, 1f);
                window.transform.position = Vector3.right * .48f;
                Assert.IsTrue(surface.SupportsOpening(cutter));
                window.transform.position = Vector3.right * .75f;
                Assert.IsFalse(surface.SupportsOpening(cutter));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
                UnityEngine.Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void AFramePresetHasATallerUpperRoomAndAllowsOutwardRidgeEnds()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
            var frame = (HouseBlockDefinition)catalog.FindDefinition("house-block-aframe-2");
            float lowerHeight=frame.SectionBase(1);
            Assert.AreEqual(lowerHeight * 1.3f, frame.DefaultHeight - lowerHeight, .0001f);
            Assert.AreEqual(lowerHeight, frame.frameRoofs.Single().extension * frame.wallHeight, .0001f);

            var document = new BuildingDocument();
            document.nodes.Add(new HouseNode { id="house", definitionId="house" });
            document.nodes.Add(new HouseFloorNode { id="ground", parentId="house", index=0, elevation=frame.wallBase });
            frame.AddBlock(document, new HouseBlockNode
            {
                id="frame", parentId="house", definitionId=frame.id, frontEave=-1f, backEave=-2f
            });
            var store = new BuildingStore("unused", _=>true);
            var restored = (HouseBlockNode)store.DecodeSaved(store.Encode(document)).Require("frame");
            Assert.AreEqual(-1f, restored.frontEave);
            Assert.AreEqual(-2f, restored.backEave);
        }

        [Test]
        public void RecoveringASaveKeepsDifferentWallHeightsAndTheCompoundLoft()
        {
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
            var plain=(HouseBlockDefinition)catalog.FindDefinition("house-block-plain");
            var frame=(HouseBlockDefinition)catalog.FindDefinition("house-block-aframe-2");
            var doc=new BuildingDocument();
            doc.nodes.Add(new HouseNode{id="house",definitionId="house"});
            doc.nodes.Add(new HouseFloorNode{id="ground",parentId="house",index=0,elevation=plain.wallBase});
            var low=new HouseBlockNode{id="low",parentId="house",definitionId=plain.id,dimensions=new Vector3(1,.6f,1)};
            var tall=new HouseBlockNode{id="tall",parentId="house",definitionId=plain.id};
            var loft=new HouseBlockNode{id="loft",parentId="house",definitionId=frame.id,frameEaveOffset=.75f};
            plain.AddBlock(doc,low);
            plain.AddBlock(doc,tall);
            frame.AddBlock(doc,loft);
            var store=new BuildingStore("unused",_=>true,reportRecovery:_=>{});
            var restored=store.DecodeSaved(store.Encode(doc));
            var a=(HouseBlockNode)restored.Require(low.id);
            var b=(HouseBlockNode)restored.Require(tall.id);
            Assert.AreEqual(a.GroundY,b.GroundY,.0001f);
            Assert.AreEqual(.6f,a.dimensions.y);
            Assert.AreEqual(1,b.dimensions.y);
            Assert.AreEqual(.75f,((HouseBlockNode)restored.Require(loft.id)).frameEaveOffset);
            Assert.AreEqual(1,restored.Children("house").OfType<HouseFloorNode>().Count(f=>f.index==1));
            Assert.AreEqual(2,frame.frameSections.Length);
            Assert.AreEqual(1,frame.frameRoofs.Single().section);
        }

        [Test]
        public void ShippedIslandLayoutsRoundTripThroughTheRepositoryFormat()
        {
            var catalogs = new[] {"BuildingItemCatalog","HouseBlockCatalog"}.Select(name =>
                AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>($"Assets/CoralBayNext/Data/{name}.asset")).ToArray();
            foreach (var catalog in catalogs) catalog.Validate();
            var world = new BuildingWorldData(catalogs,() => System.Threading.Tasks.Task.CompletedTask);
            var store = world.Layouts.Open("catalog-round-trip-test");
            var paths = Directory.GetFiles("Assets/CoralBayNext/Data/ArrivalIslands","*-layout.json");
            Assert.IsNotEmpty(paths);
            foreach (var path in paths)
            {
                var original = store.Decode(File.ReadAllText(path));
                var restored = store.DecodeSaved(store.Encode(original));
                Assert.AreEqual(original.documentId,restored.documentId,path);
                CollectionAssert.AreEqual(original.nodes.Select(n=>n.id),restored.nodes.Select(n=>n.id),path);
            }
        }

        [TestCase("hanging-chair",1)]
        [TestCase("hammock",2)]
        public void SuspensionVariantsUseThePrefabWhenRestoringAnchors(string originalId,int supports)
        {
            var shipped = AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            var variant = UnityEngine.Object.Instantiate(shipped.Find(originalId));
            var catalog = ScriptableObject.CreateInstance<BuildingItemCatalog>();
            try
            {
                variant.id = "new-seat";
                catalog.Register(variant);
                var world = new BuildingWorldData(new[] {catalog},() => System.Threading.Tasks.Task.CompletedTask);
                var store = world.Layouts.Open("suspension-round-trip-test");
                var item = new ItemNode {id="seat",itemId=variant.id}.AddPart(new SuspensionPart {ends=new SuspensionAnchor[supports]});
                item.RequirePart<SuspensionPart>().ends[0].worldPoint = Vector3.up;
                var doc = new BuildingDocument();
                doc.nodes.Add(item);
                var restored = (ItemNode)store.DecodeSaved(store.Encode(doc)).Require(item.id);
                Assert.AreEqual(supports,restored.Get<SuspensionPart>()?.ends.Length);
                Assert.AreEqual(Vector3.up,restored.RequirePart<SuspensionPart>().ends[0].worldPoint);
                Assert.IsTrue(shipped.Find(originalId).CanReplaceWith(variant));
                item.Ensure<SuspensionPart>().ends = new SuspensionAnchor[3-supports];
                Assert.IsFalse(variant.AcceptsSavedNode(doc,item,world.Find));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(catalog);
                UnityEngine.Object.DestroyImmediate(variant);
            }
        }

        [Test]
        public void SavedLayoutRecoversWithoutAnEditorOrAnItemPrefab()
        {
            string folder=Path.Combine(Path.GetTempPath(),"CoralBay-layout-"+Guid.NewGuid().ToString("N"));
            try
            {
                string warning=null;
                var store = new BuildingStore(Path.Combine(folder,"layout.json"),_=>true,
                    (_,node)=>node.id!="broken",message=>warning=message);
                var layout = new BuildingDocument();
                layout.nodes.Add(new GroupNode {id="keep"});
                layout.nodes.Add(new GroupNode {id="broken"});
                layout.nodes.Add(new GroupNode {id="dependent",parentId="broken"});
                store.Save(layout);
                var recovered=store.Load();
                CollectionAssert.AreEqual(new[] {"keep"},recovered.nodes.Select(node=>node.id));
                Assert.IsNotNull(warning);
                Assert.AreEqual(layout.documentId,recovered.documentId);
            }
            finally { if(Directory.Exists(folder)) Directory.Delete(folder,true); }
        }
    }
}


