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
                chair.displayName = "椅子";
                catalog.Register(chair);
                var world = new BuildingWorldData(new[] { catalog }, null);
                Assert.AreEqual("椅子", world.DisplayName(node));
                chair.displayName = "Chair";
                Assert.AreEqual("Chair", world.DisplayName(node));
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
            var passage=(ItemNode)doc.Require(room.landing.hostId);
            Assert.AreEqual(passage.parentId,area.parentId);
            Assert.AreEqual("lower",room.landing.key);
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
            var passage=new ItemNode {id="passage",itemId="restaurant-deck"};
            var area=new AreaNode {id="restaurant"};
            doc.nodes.Add(passage);
            doc.nodes.Add(area);
            var structure=area.AddLayer(doc,AreaLayerKind.Structure);
            area.AddLayer(doc,AreaLayerKind.Interior);
            area.AddLayer(doc,AreaLayerKind.Exterior);
            doc.nodes.Add(new ItemNode {id="room",parentId=structure.id,itemId="restaurant-vault",
                landing=new PassageLandingLink(passage.id,"lower")});
            var session=new BuildingSession(doc,_=>true);
            var copy=session.Duplicate(area.id);
            Assert.IsNull(session.Document.ItemsIn(copy).OfType<ItemNode>().Single().landing);
            session.Delete(passage.id);
            Assert.IsNull(((ItemNode)session.Document.Require("room")).landing);
            session.Undo();
            Assert.AreEqual("room",session.Document.LandingOccupant(passage.id,"lower").id);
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
            var room=doc.ItemsIn(area).OfType<ItemNode>().Single(n=>n.landing!=null);
            string host=room.landing.hostId;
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
            var platform=new ItemNode { id="deck", itemId=type.id, platformOutline=shape };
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
            var deck=new ItemNode{id="deck",itemId=type.id,platformOutline=shape};
            var doc=new BuildingDocument{nodes={deck}};
            var store=new BuildingStore("unused",_=>true);
            var saved=store.Decode(store.Encode(doc));
            var restored=(ItemNode)saved.Require(deck.id);
            Assert.IsTrue(PlatformOutline.SameShape(shape,restored.platformOutline));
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
            var platform=new ItemNode {id="platform",itemId=ItemNode.UnderseaPlatformId,platformOutline=shape};
            var area=new AreaNode { id="nook",presetId="lagoon-dining-nook" };
            var doc=new BuildingDocument { nodes={area,platform} };
            area.AddLayer(doc,AreaLayerKind.Structure);
            area.AddLayer(doc,AreaLayerKind.Interior);
            platform.parentId=area.AddLayer(doc,AreaLayerKind.Exterior).id;
            var store=new BuildingStore("outline-test",_=>true);
            var restored=(ItemNode)store.DecodeSaved(store.Encode(doc)).Require(platform.id);
            Assert.AreEqual(4,restored.platformOutline.sides.Sum(side=>side.Count));
            Assert.AreEqual(knot.outgoing,restored.platformOutline.At(0,0).outgoing);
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
            const string json = @"{""version"":1,""documentId"":""partial-layout"",""nodes"":[
                {""type"":""group"",""id"":""keep"",""parentId"":""""},
                {""type"":""unknown-test-kind"",""id"":""unknown"",""parentId"":""""},
                {""type"":""group"",""id"":""child"",""parentId"":""unknown""}]}";
            var store = new BuildingStore("unused",_=>true,reportRecovery:_=>{});
            CollectionAssert.AreEqual(new[] {"keep"},store.DecodeSaved(json).nodes.Select(n=>n.id));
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
                var item = new ItemNode {id="seat",itemId=variant.id,hammockEnds=new HammockEnd[supports]};
                item.hammockEnds[0].worldPoint = Vector3.up;
                var doc = new BuildingDocument();
                doc.nodes.Add(item);
                var restored = (ItemNode)store.DecodeSaved(store.Encode(doc)).Require(item.id);
                Assert.AreEqual(supports,restored.hammockEnds.Length);
                Assert.AreEqual(Vector3.up,restored.hammockEnds[0].worldPoint);
                Assert.IsTrue(shipped.Find(originalId).CanReplaceWith(variant));
                item.hammockEnds = new HammockEnd[3-supports];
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


