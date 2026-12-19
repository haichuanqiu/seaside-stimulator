using System;
using System.IO;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Editor
{
    internal static class PostmarkPoolVilla
    {
        const string Menu = "Tools/Coral Bay/邮戳小岛/将池畔水屋接到现有栈道";
        const string Entrance = "postmark-lagoon-entry";

        [MenuItem(Menu)]
        static void Place()
        {
            var editor = UnityEngine.Object.FindObjectsByType<IslandBuildingEditor>(FindObjectsSortMode.None)
                .FirstOrDefault(e => e.IsEditing && e.Session != null && Path.GetFileName(e.Store?.Path) == "postmark.json");
            if (!editor || editor.HasActivePreview)
            {
                EditorUtility.DisplayDialog("池畔水屋", "请在邮戳小岛进入建造模式，结束当前拖拽后再放置。", "好");
                return;
            }

            try
            {
                var doc = editor.Session.Document;
                var eligible = doc.nodes.OfType<BoardwalkNode>()
                    .Where(p => !p.IsRailing && editor.FindDefinition(p.definitionId) is BoardwalkDefinition road && !road.flagstoneMaterial).ToArray();
                var path = eligible.FirstOrDefault(p => p.id == editor.SelectedId);
                var platforms = doc.nodes.OfType<ItemNode>().Where(n => n.itemId == "sea-platform" && string.IsNullOrEmpty(n.parentId)).ToArray();
                var platform = platforms.FirstOrDefault(n => n.id == editor.SelectedId);
                if (path == null && platform == null && eligible.Length + platforms.Length == 1)
                {
                    path = eligible.FirstOrDefault();
                    platform = platforms.FirstOrDefault();
                }
                if (path == null && platform == null) throw new InvalidOperationException("请选中要连接的木栈道或海上平台。");
                string filename = Path.Combine(Application.dataPath, "../Docs/PlayerLayouts/postmark-pool-villa.json");
                var villa = editor.Store.Decode(File.ReadAllText(filename));
                var island = AssetDatabase.LoadAssetAtPath<ArrivalIslandDefinition>("Assets/CoralBayNext/Data/ArrivalIslands/postmark.asset");
                if (platform != null)
                {
                    editor.Session.Execute("连接池畔水屋", d => AttachPlatform(d,villa,platform.id,editor.FindDefinition,island.walkArrivalPoint));
                    editor.status.text = "平台已接上水屋，可撤销或保存。";
                    return;
                }
                var points = editor.Anchors.LocalPoints(path);
                var pose = path.transform;
                Vector3 World(Vector3 p) => pose.position + Quaternion.Euler(0,pose.yaw,0) * (p * pose.scale);
                int end = new[] {0, points.Count-1}.Where(i => path.points[i].target == null)
                    .OrderByDescending(i => Vector3.ProjectOnPlane(World(points[i]) - island.walkArrivalPoint, Vector3.up).sqrMagnitude)
                    .DefaultIfEmpty(-1).First();
                if (end < 0) throw new InvalidOperationException("这段栈道两端都已连接，请选另一段。");
                var adjacent = World(points[end == 0 ? 1 : end-1]);
                var deck = World(points[end]) + Vector3.up * (BoardwalkViewCurrent.DeckHeight * pose.scale);
                var entry = (ItemNode)villa.Require(Entrance);
                var prefab = ((BuildingItemDefinition)editor.FindDefinition(entry.itemId)).prefab;
                var socket = prefab.GetComponentsInChildren<IslandAnchorSocket>(true).Single(s => s.anchorId == "entrance");
                editor.Session.Execute("连接池畔水屋", d => Attach(d, villa, path.id, end, deck, adjacent, socket));
                editor.status.text = "水屋已接上栈道，可撤销或保存。";
            }
            catch (Exception error) { EditorUtility.DisplayDialog("池畔水屋", error.Message, "好"); }
        }

        internal static void Attach(BuildingDocument doc, BuildingDocument villa, string pathId, int end,
            Vector3 deck, Vector3 adjacent, IslandAnchorSocket socket)
        {
            if (villa.nodes.Any(n => doc.Find(n.id) != null)) throw new InvalidOperationException("这栋池畔水屋已经在岛上了。");
            var path = (BoardwalkNode)doc.Require(pathId);
            if (path.points[end].target != null) throw new InvalidOperationException("栈道端点已被占用。");
            var entry = (ItemNode)villa.Require(Entrance);
            var facing = Quaternion.Euler(0,entry.transform.yaw,0);
            var local = socket.transform.root.InverseTransformPoint(socket.transform.position);
            var original = entry.transform.position + facing * Vector3.Scale(local,entry.dimensions) * entry.transform.scale;
            var inward = Vector3.ProjectOnPlane(adjacent-deck,Vector3.up);
            if (inward.sqrMagnitude < .00001f) throw new InvalidOperationException("栈道端点需要一段水平方向。");
            var originalFacing = facing * socket.transform.root.InverseTransformDirection(socket.transform.forward);
            float angle = Vector3.SignedAngle(originalFacing,inward,Vector3.up);
            AddVilla(doc,villa,original,deck,angle);
            path.points[end].target = new PathAnchorReference {targetId=entry.id, anchor="socket", pointId=socket.anchorId};
        }

        // Dock the villa's existing lower stair to the platform and keep both flights editable.
        internal static void AttachPlatform(BuildingDocument doc,BuildingDocument villa,string platformId,
            Func<string,BuildingDefinition> find,Vector3 arrival)
        {
            if (villa.nodes.Any(n=>doc.Find(n.id)!=null)) throw new InvalidOperationException("这栋池畔水屋已经在岛上了。");
            var platform=(ItemNode)doc.Require(platformId);
            var stair=(BezierStairNode)villa.Require("postmark-lagoon-sea-steps");
            var type=find("sea-platform");
            var source=type.edgeProvider.Edges(doc,platform,type,new PathAnchorResolver(doc,null,find))
                .SelectMany(e=>e.Ranges.Select(range=>(edge:e,t:(range.x+range.y)*.5f)))
                .OrderByDescending(s=>Vector3.ProjectOnPlane(s.edge.WorldPoint(s.t)-arrival,Vector3.up).sqrMagnitude)
                .First();
            var lower=source.edge.WorldPoint(source.t);
            var tangent=source.edge.WorldPoint(Mathf.Clamp01(source.t+.001f))-source.edge.WorldPoint(Mathf.Clamp01(source.t-.001f));
            var seaward=Vector3.Cross(Vector3.up,tangent).normalized;
            var controls=stair.path.GetControlPoints();
            var rotation=Quaternion.Euler(0,stair.transform.yaw,0);
            var foot=stair.transform.position+rotation*(controls[0]*stair.transform.scale);
            var ascent=Vector3.ProjectOnPlane(rotation*(controls[^1]-controls[0]),Vector3.up);
            float yaw=Vector3.SignedAngle(ascent,seaward,Vector3.up);
            AddVilla(doc,villa,foot,lower,yaw,Entrance);
            var placed=(BezierStairNode)doc.Require(stair.id);
            placed.startAnchor=new StairEdgeAnchor{hostId=platform.id,edgeKey=source.edge.Key,t=source.t};
        }

        static void AddVilla(BuildingDocument doc,BuildingDocument villa,Vector3 original,Vector3 deck,float angle,string skip=null)
        {
            var turn = Quaternion.Euler(0,angle,0);
            Vector3 Align(Vector3 p) => deck + turn * (p-original);
            foreach (var source in villa.nodes)
            {
                if (source.id == skip) continue;
                var node = source.Copy();
                if (node is SpatialNode spatial)
                {
                    spatial.transform.position = Align(spatial.transform.position);
                    spatial.transform.yaw = Mathf.Repeat(spatial.transform.yaw+angle,360);
                }
                if (node is ItemNode item && item.Get<SuspensionPart>()?.ends != null)
                    for (int i=0;i<item.Get<SuspensionPart>()?.ends.Length;i++)
                    {
                        var mount = item.RequirePart<SuspensionPart>().ends[i];
                        if (mount.worldPoint.HasValue) mount.worldPoint = Align(mount.worldPoint.Value);
                        mount.fallback = Align(mount.fallback);
                        item.RequirePart<SuspensionPart>().ends[i] = mount;
                    }
                doc.nodes.Add(node);
            }
        }
    }
}
