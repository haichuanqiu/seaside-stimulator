using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CoralBayNext.Director.Tests
{
    public sealed class BalconyLayoutTests
    {
        readonly BuildingStore store=new BuildingStore("unused",id=>true);

        [TestCase(false)]
        [TestCase(true)]
        public void NewRailingEndsMeetRenderedRoofCorners(bool replaceRoom)
        {
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var root=new GameObject("Test house");
                SceneManager.MoveGameObjectToScene(root,scene);
                var handler=root.AddComponent<HouseBlockBuildingHandler>();
                handler.catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
                var type=handler.Definition("house-block-balcony");
                var doc=new BuildingDocument();
                doc.nodes.Add(new HouseNode{id="house",name="House",definitionId="sea-house"});
                doc.nodes.Add(new HouseFloorNode{id="floor",parentId="house",name="Floor"});
                var session=new BuildingSession(doc,id=>true);
                var pose=new WorldPose(new Vector3(11,3,7),47,1.2f);
                var old=new HouseBlockNode{definitionId=HouseBlockDefinition.PlainId,parentId="house",dimensions=new Vector3(1.7f,.9f,1.1f)};
                string id=replaceRoom ? handler.CreateReplacement(session,old,type,pose) :
                    handler.Create(session,type.id,"house",pose.Position);
                var block=(HouseBlockNode)session.Document.Require(id);
                var room=new GameObject("Room");
                room.transform.SetParent(root.transform,false);
                room.AddComponent<NodeView>().Bind(id,type.id,type);
                room.transform.SetPositionAndRotation(block.transform.position,Quaternion.Euler(0,block.transform.yaw,0));
                room.transform.localScale=Vector3.one*block.transform.scale;
                handler.CreateView(block,room);
                handler.SyncView(block,room,session.Document,null);
                root.AddComponent<HouseRoomConnectivity>().RefreshNow();
                var roof=root.GetComponentsInChildren<MeshFilter>(true).Single(f=>f.name=="Balcony "+id+"/roof");
                var vertices=roof.sharedMesh.vertices.Select(v=>roof.transform.TransformPoint(v)).ToArray();
                var rails=session.Document.Children(id).Cast<BoardwalkNode>().ToArray();
                Assert.That(rails.Length,Is.EqualTo(4));
                foreach(var rail in rails)
                    foreach(var knot in rail.points)
                    {
                        var end=session.Document.World(rail.id).Point(knot.position);
                        Assert.That(vertices.Min(v=>Vector3.Distance(v,end)),Is.LessThan(.001f));
                    }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void RemovedAndReplacedSidesSurviveReload()
        {
            var type=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>("Assets/CoralBayNext/Runtime/SpecialItems/HouseBlockBalcony/house-block-balcony.asset");
            Assert.That(type.edgeProvider,Is.Not.Null);
            var doc=new BuildingDocument();
            doc.nodes.Add(new HouseNode{id="house",name="Villa",definitionId="sea-house"});
            doc.nodes.Add(new HouseFloorNode{id="floor",parentId="house",name="Floor"});
            type.AddBlock(doc,new HouseBlockNode{id="balcony",parentId="house",name="Balcony",definitionId=type.id});
            var rails=doc.Children("balcony").Cast<BoardwalkNode>().ToArray();
            Assert.That(rails.Length,Is.EqualTo(4));
            Assert.That(rails.All(r=>r.width==0 && r.curve is OffsetBezierPath {fittedToEdge:true,edgeHostId:"balcony"} && r.points.All(p=>p.target==null)),Is.True);
            var edges=type.edgeProvider.Edges(doc,doc.Require("balcony"),type,null).ToArray();
            foreach(var rail in rails)
            {
                var fit=(OffsetBezierPath)rail.curve;
                var edge=edges.Single(e=>e.Key==fit.edgeKey);
                var manual=edge.Fit(type.defaultBalconyRail,"balcony","balcony",new UnityEngine.Vector2(0,1));
                Assert.That(manual.points.Select(p=>p.position),Is.EqualTo(rail.points.Select(p=>p.position)));
                Assert.That(manual.PathAdjustment,Is.EqualTo(rail.PathAdjustment));
            }
            doc.nodes.Remove(rails[0]);
            rails[1].definitionId="railing";
            var saved=store.DecodeSaved(store.Encode(doc));
            Assert.That(saved.Find(rails[0].id),Is.Null);
            Assert.That(((BoardwalkNode)saved.Require(rails[1].id)).definitionId,Is.EqualTo("railing"));
            Assert.That(saved.Children("balcony").Count(),Is.EqualTo(3));
        }

        [Test]
        public void MalformedMiddleRecordDoesNotSwallowLaterItems()
        {
            var doc=new BuildingDocument();
            doc.nodes.Add(new GroupNode{id="first",name="First"});
            doc.nodes.Add(new GroupNode{id="broken",name="Broken"});
            doc.nodes.Add(new GroupNode{id="child",parentId="broken",name="Child"});
            doc.nodes.Add(new GroupNode{id="last",name="Last"});
            string json=store.Encode(doc);
            int value=json.IndexOf("\"Broken\"",System.StringComparison.Ordinal);
            int end=json.IndexOf('}',value);
            json=json.Substring(0,value)+"\"unfinished"+json.Substring(end+1);
            var saved=store.DecodeSaved(json);
            Assert.That(saved.documentId,Is.EqualTo(doc.documentId));
            Assert.That(saved.nodes.Select(n=>n.id),Is.EquivalentTo(new[]{"first","last"}));
        }
    }
}
