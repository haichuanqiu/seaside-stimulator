using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        string houseSynchronizationScope => Session?.NodeUpdateScope;
        int userCommitFrame = -1;
        internal int FixtureCutRevision => userCommitFrame == Time.frameCount ? Session.Revision : -1;
        void PrepareBuildingConnections(BuildingDocument candidate)
        {
            if(changingCanopy!=null && houseSynchronizationScope==changingCanopy)return;
            if(houseSynchronizationScope==null){ResolveBuildingConnections(candidate);return;}
            Layout.Curtains.ResolveCurtains(candidate);
            var hosts=new HashSet<string>();
            HousePlacement.CollectChangedRoomEdges(Session.Document,houseSynchronizationScope,DefinitionForNode,candidate,hosts);
            CollectChangedPlatformEdges(Session.Document,candidate,hosts);
            foreach(var stair in candidate.nodes.OfType<BezierStairNode>().Where(n=>candidate.IsInside(n.id,houseSynchronizationScope)))hosts.Add(stair.id);
            if(hosts.Count>0)RefitEdgeAttachments(candidate,hosts);
        }
        internal void WithHouseSynchronization(string houseId,Action action)
        {
            var doc=Session.Document;
            bool linkedOutside=doc.nodes.OfType<BoardwalkNode>().Any(path=>!doc.IsInside(path.id,houseId) &&
                path.points.Any(k=>k.target?.anchor=="socket" && doc.IsInside(k.target.targetId,houseId)));
            Session.WithUpdateScope(linkedOutside ? null : houseId, action);
        }
        void Sync()
        {
            if(changingCanopy!=null && Session.IsUserCommit && Session.NodeUpdateScope==changingCanopy &&
               Session.Document.Find(changingCanopy) is ItemNode plant && VineRoot(changingCanopy) is Transform pot)
            {
                pot.GetComponent<ClimbingVine>().ApplyBrush(plant,fertilizing,vineBrush);
                return;
            }
            FollowReplacement();
            ClearLandings();
            QueueNewRooms();
            // Fixture cuts arrive in LateUpdate, after the synchronous view refresh.
            userCommitFrame = Session.IsUserCommit ? Time.frameCount : -1;
            EndHeldTurn(false);
            if(houseSynchronizationScope!=null && Session?.PreviousDocument!=null &&
                TrySynchronizeHouse(houseSynchronizationScope,Session.PreviousDocument))return;
            SynchronizeViewsAsync(false).GetAwaiter().GetResult();
        }

        bool TrySynchronizeHouse(string houseId,BuildingDocument before)
        {
            var doc=Session.Document;
            if(!content || doc.Find(houseId) is not HouseNode || before.Find(houseId) is not HouseNode)return false;
            var affected=doc.SubtreeIds(houseId);
            var removed=before.SubtreeIds(houseId).Where(id=>doc.Find(id)==null).ToArray();
            foreach(var id in removed)
                if(objects.Remove(id,out var old)) { ForgetAnchors(id);hiddenForConstruction.Remove(id);if(old){old.SetActive(false);Destroy(old);} }
            var ordered=affected.Select(doc.Require).OrderBy(node=>Depth(doc,node)).ToArray();
            Anchors=CreateAnchorResolver(doc);
            var islandWorld=content.GetComponentInParent<ArrivalIslandWorld>();
            foreach(var node in ordered)
            {
                if(objects.ContainsKey(node.id))continue;
                CreateLiveView(node,islandWorld);
            }
            foreach(var node in ordered)
            {
                PositionView(doc,node,objects,content);
            }
            SyncPlatformCuts(doc, ordered);
            foreach (var node in ordered)
            {
                ApplyView(doc, node, false);
                IndexAnchors(node);
            }
            Physics.SyncTransforms();
            if(objects.TryGetValue(houseId,out var houseRoot))RefreshHouseOpenings(houseRoot.GetComponentInChildren<HouseView>(true));
            Refresh();UpdateConstructionBudget();
            return true;
        }

        async Awaitable SynchronizeViewsAsync(bool initialLoad, System.Action<float> progress = null)
        {
            const double frameBudget = 0.003;
            double deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
            var deferredViews = initialLoad ? new List<Func<Awaitable>>() : null;
            if(!content||Session==null)return;var doc=Session.Document;Anchors=CreateAnchorResolver(doc);
            // Walk placement only appends a node or a prefab assembly. Existing views may
            // currently hold a rider, an open door or a moving rigidbody.
            var changedItem = initialLoad ? null : Session.ChangedItem;
            var editorItem = changedItem == null ? null : doc.Find(changedItem.id) as ItemNode;
            if (changedItem != null && editorItem == null && objects.Remove(changedItem.id,out var removed))
            {
                ForgetAnchors(changedItem.id);
                bool hasCuts = AffectsCuts(removed);
                var cutHouse=hasCuts ? removed.GetComponentInParent<HouseView>(true) : null;
                removed.SetActive(false);
                removed.transform.SetParent(null,true);
                Destroy(removed);
                hiddenForConstruction.Remove(changedItem.id);
                if (SelectedId == changedItem.id) SelectedId = null;
                if (changedItem.Has<PlatformPart>()) SyncPlatformChain(doc,changedItem.parentId);
                if (cutHouse) RefreshHouseOpenings(cutHouse);
                else if (hasCuts) RefreshNegativeSpaces();
                Refresh(); UpdateConstructionBudget();
                return;
            }
            var assembly = initialLoad ? null : Session.ChangedAssembly;
            var added = syncNewNodesOnly || editorItem != null || assembly != null ? new HashSet<string>() : null;
            if (added != null && updatedWorldItem != null) added.Add(updatedWorldItem);
            if (added == null)
                foreach(var o in objects.Values)if(o)o.transform.SetParent(content,true);
            bool cutsChanged = added == null;
            static bool AffectsCuts(GameObject obj) => obj.GetComponentInChildren<RuntimeNegativeSpace>(true) ||
                obj.GetComponentInChildren<RuntimeCutSurface>(true);
            if (assembly != null)
            {
                foreach (var node in assembly)
                {
                    if (doc.Find(node.id)!=null || !objects.Remove(node.id,out var obj)) continue;
                    ForgetAnchors(node.id);
                    hiddenForConstruction.Remove(node.id);
                    cutsChanged |= AffectsCuts(obj);
                    obj.SetActive(false);
                    Destroy(obj);
                }
            }
            else if (walkPlacementIds == null && editorItem == null)
            {
                foreach(var id in objects.Keys.ToArray())
                {
                    var n = doc.Find(id);
                    string itemId = NodeDefinitionId(n);
                    if(n==null||objects[id].GetComponent<NodeView>().AssetId!=itemId){var o=objects[id];if(o){cutsChanged = cutsChanged || AffectsCuts(o);o.SetActive(false);Destroy(o);}objects.Remove(id);ForgetAnchors(id);}
                }
            }

            var candidates = assembly != null ? assembly.Select(n=>doc.Find(n.id)).Where(n=>n!=null) :
                editorItem != null ? new BuildingNode[] { editorItem }.AsEnumerable() :
                walkPlacementIds != null && Session.PendingAppendId is string inserted ? new[] { doc.Require(inserted) }.AsEnumerable() :
                added == null ? doc.nodes.AsEnumerable() :
                doc.nodes.Where(node => !objects.ContainsKey(node.id) || added.Contains(node.id));
            var ordered=candidates.OrderBy(node=>Depth(doc,node)).ToArray();
            var islandWorld = content.GetComponentInParent<ArrivalIslandWorld>();
            int finished = 0;
            foreach(var node in ordered)if(!objects.ContainsKey(node.id))
            {
                var root = CreateLiveView(node,islandWorld);
                progress?.Invoke(.55f * ++finished / ordered.Length);
                added?.Add(node.id);
                walkPlacementIds?.Add(node.id);
                if(initialLoad)PositionView(doc,node,objects,content);
                if (initialLoad && HandlerFor(node) is { } handler && handler.NodeKind == node.Type)
                {
                    if (handler.SyncBeforeChildren)
                        handler.SyncView(node,root,doc,Anchors);
                    var finish = handler.PrepareInitialView(root);
                    if (finish != null) deferredViews.Add(finish);
                }
                if (initialLoad && Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
                    deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                }
            }
            if(!initialLoad)foreach(var node in ordered)
                if(added == null || added.Contains(node.id)) PositionView(doc,node,objects,content);
            // A leaf only affects its own platform chain. An assembly owns its root.
            if (editorItem != null || assembly != null || Session.PendingAppendId != null)
                SyncPlatformCuts(doc, ordered);
            else
                SyncPlatformCuts(doc, doc.nodes);
            foreach (var node in (added == null ? doc.nodes.AsEnumerable() : ordered))
            {
                ApplyView(doc, node, initialLoad);
                progress?.Invoke(.55f + .45f * (++finished - ordered.Length) / ordered.Length);
                if (initialLoad && Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    await Awaitable.NextFrameAsync(destroyCancellationToken);
                    deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                }
            }
            if (editorItem != null)
            {
                Physics.SyncTransforms();
                IndexAnchors(editorItem);
                negativeSpaces.RegisterPlaced(new[] { objects[editorItem.id] }, content);
                Refresh(); UpdateConstructionBudget();
                return; // PlaceAt refreshes the inspector and hierarchy after selecting the new item.
            }
            if (walkPlacementIds != null) return; // Visibility and cutters are finalized once, after the placement is committed.
            if(doc.Find(SelectedId)==null)SelectedId=null;
            bool visibilityChanged = ApplyConstructionVisibility(false);
            Physics.SyncTransforms();
            if (cutsChanged || visibilityChanged || added.Any(id => objects.TryGetValue(id, out var obj) && AffectsCuts(obj)))
                negativeSpaces.Synchronize(objects.Values,content);
            if (initialLoad && deferredViews.Count > 0) FinishHousesAsync(deferredViews, Session);
            if (added == null) { anchorCells.Clear(); anchorOwnership.Clear(); }
            foreach (var node in ordered) IndexAnchors(node);
            Refresh();UpdateConstructionBudget();
        }
        // The playable layout is ready. Publish house meshes independently of arrival.
        async void FinishHousesAsync(List<Func<Awaitable>> views, BuildingSession owner)
        {
            var token = destroyCancellationToken;
            foreach (var finish in views)
            {
                try
                {
                    await Awaitable.NextFrameAsync(token);
                    if (Session != owner) return;
                    await finish();
                }
                catch (OperationCanceledException) { if (token.IsCancellationRequested) return; }
                catch (Exception error) { Debug.LogException(error, this); }
            }
        }

        void ApplyView(BuildingDocument doc, BuildingNode node, bool initialLoad)
        {
            var root = objects[node.id];
            if (node is ItemNode ordinary) root.GetComponent<NodeView>().Apply(ordinary);
            var handler = HandlerFor(node);
            if (initialLoad && handler && handler.NodeKind == node.Type && handler.SyncBeforeChildren) return;
            handler?.SyncView(node, root, doc, Anchors);
            if (root.TryGetComponent<GroundedPosts>(out var posts)) posts.Invalidate();
            if (node is ItemNode item && item.Get<SuspensionPart>()?.ends is { } ends)
                root.GetComponentInChildren<ISuspensionView>(true)?.BindSupports(Mounts, ends);
        }

        // Selection only. Plants never become physics surfaces or block placement.
        readonly List<(NodeView node,Renderer visual)> borderPlants=new();
        NodeView PickBorderPlant(Ray ray,float limit)
        {
            NodeView nearest=null;
            for(int i=borderPlants.Count-1;i>=0;i--)
            {
                var (node,visual)=borderPlants[i];
                if(!node || !visual)
                {
                    borderPlants[i]=borderPlants[borderPlants.Count-1];
                    borderPlants.RemoveAt(borderPlants.Count-1);
                    continue;
                }
                if(!visual.enabled || !visual.gameObject.activeInHierarchy) continue;
                // Fit a soft outline inside the padded wind bounds.
                var bounds=visual.localBounds;
                var radii=bounds.extents*.69f;
                if(radii.x<=0 || radii.y<=0 || radii.z<=0) continue;
                var inv=new Vector3(1/radii.x,1/radii.y,1/radii.z);
                var local=visual.worldToLocalMatrix;
                var o=Vector3.Scale(local.MultiplyPoint3x4(ray.origin)-bounds.center,inv);
                var d=Vector3.Scale(local.MultiplyVector(ray.direction),inv);
                float a=Vector3.Dot(d,d),b=Vector3.Dot(o,d),c=Vector3.Dot(o,o)-1;
                float disc=b*b-a*c;
                if(a<=0 || disc<0 || (b>0 && c>0)) continue;
                float hit=Mathf.Max(0,(-b-Mathf.Sqrt(disc))/a);
                if(hit>=limit) continue;
                limit=hit;
                nearest=node;
            }
            return nearest;
        }
        GameObject CreateLiveView(BuildingNode node, ArrivalIslandWorld world)
        {
            var root = CreateNodeView(node, objects, content);
            var view=root.GetComponent<NodeView>();
            if(view.Definition && view.Definition.itemType=="garden-border" &&
               root.GetComponentInChildren<MeshRenderer>(true) is MeshRenderer visual)
                borderPlants.Add((view,visual));
            ResidentBuildingBindings.Bind(root,view.Definition,node);
            if (world) world.InitializeEnvironmentConsumers(root);
            return root;
        }

        GameObject CreateNodeView(BuildingNode node, Dictionary<string,GameObject> views, Transform parent)
        {
            // Runtime identity wrapper. The model and configured components belong to its prefab.
            var root = new GameObject(DisplayName(node), typeof(NodeView));
            root.transform.SetParent(parent,false);
            var key = NodeDefinitionId(node);
            root.GetComponent<NodeView>().Bind(node.id,key,FindDefinition(key));
            // Register before invoking setup so failed placements can remove a partial view.
            views.Add(node.id,root);
            Editors.CreateView(node,root);
            return root;
        }

        void PositionView(BuildingDocument doc, BuildingNode node, Dictionary<string,GameObject> views, Transform container)
        {
            var parent = doc.Find(node.parentId);
            var holder = container;
            if (parent != null)
            {
                var host = views[parent.id];
                // Surface attachments use world poses. Inheriting non-uniform scale shears them.
                holder = parent.HasPart<IChildSurface>() ? host.transform.parent :
                    HandlerFor(parent)?.ChildParent(parent,host) ?? host.transform;
            }
            var view = views[node.id].transform;
            if (view.parent != holder) view.SetParent(holder,false);
            if (node is SpatialNode spatial)
            {
                var pose = spatial.transform;
                view.SetPositionAndRotation(pose.position,Quaternion.Euler(0,pose.yaw,0));
                var dimensions = node is ItemNode item ? item.dimensions : Vector3.one;
                view.localScale = dimensions * (pose.scale / Mathf.Max(.001f,holder.lossyScale.x));
            }
            else
            {
                view.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                view.localScale = Vector3.one;
            }
            view.name = DisplayName(node);
        }

        static int Depth(BuildingDocument doc,BuildingNode node){int depth=0;for(var p=doc.Find(node.parentId);p!=null;p=doc.Find(p.parentId))depth++;return depth;}

        void SyncPlatformCuts(BuildingDocument document, IEnumerable<BuildingNode> changed)
        {
            // Outlines must be updated before any parent reads its child decks.
            var affected = new HashSet<string>();
            foreach (var node in changed)
            {
                if (node is not ItemNode platform || !platform.Has<PlatformPart>() ||
                    !objects.TryGetValue(platform.id, out var root)) continue;
                root.GetComponentInChildren<RuntimeCutSurface>(true).SetOutline(platform.Get<OutlinePart>()?.shape);
                foreach (var owner in document.PlatformChain(platform.id))
                    if (!affected.Add(owner.id)) break;
            }
            foreach (var id in affected) SyncPlatformCut(document, id);
        }

        internal void SyncPlatformChain(BuildingDocument document,string id)
        {
            foreach (var platform in document.PlatformChain(id)) SyncPlatformCut(document,platform.id);
        }

        void SyncPlatformCut(BuildingDocument document,string id)
        {
            if (document.Find(id) is not ItemNode platform || !platform.Has<PlatformPart>() || !objects.TryGetValue(id,out var root)) return;
            var deck = root.GetComponentInChildren<RuntimeCutSurface>(true);
            var descendants=document.PlatformDescendants(id).Where(n=>objects.ContainsKey(n.id))
                .Select(n=>objects[n.id].GetComponentInChildren<RuntimeCutSurface>(true)).ToArray();
            deck.SetChildPlatforms(descendants);
            if (deck.TryGetComponent<PlatformAir>(out var air)) air.ApplyItem(platform);
            if(root.TryGetComponent<GroundedPosts>(out var posts)) posts.SetPlatformDecks(descendants);
        }
    }
}
