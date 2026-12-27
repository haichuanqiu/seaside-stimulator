using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class BuildViewsController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildViewsController(IslandBuildingEditor _owner) => this._owner = _owner;

        internal void Sync()
        {
            if (_owner.LocalEdit.TryRefresh(_owner.Session)) return;
            _owner.ObjectToolsFeature.FollowReplacement();
            _owner.LandingFeature.ClearLandings();
            _owner.LandingFeature.QueueNewRooms();
            // Fixture cuts arrive in LateUpdate, after the synchronous view refresh.
            _owner.userCommitFrame = _owner.Session.IsUserCommit ? Time.frameCount : -1;
            _owner.RotationFeature.EndHeldTurn(false);
            if(_owner.houseSynchronizationScope!=null && _owner.Session?.PreviousDocument!=null &&
                TrySynchronizeHouse(_owner.houseSynchronizationScope,_owner.Session.PreviousDocument))return;
            SynchronizeViewsAsync(false).GetAwaiter().GetResult();
        }

        bool TrySynchronizeHouse(string houseId,BuildingDocument before)
        {
            var doc=_owner.Session.Document;
            if(!_owner.content || doc.Find(houseId) is not HouseNode || before.Find(houseId) is not HouseNode)return false;
            var affected=doc.SubtreeIds(houseId);
            var removed=before.SubtreeIds(houseId).Where(id=>doc.Find(id)==null).ToArray();
            foreach(var id in removed)
                if(_owner.objects.Remove(id,out var old)) { _owner.ForgetAnchors(id);_owner.hiddenForConstruction.Remove(id);if(old){old.SetActive(false);IslandBuildingEditor.Destroy(old);} }
            var ordered=affected.Select(doc.Require).OrderBy(node=>IslandBuildingEditor.Depth(doc,node)).ToArray();
            _owner.Anchors=_owner.CreateAnchorResolver(doc);
            var islandWorld=_owner.content.GetComponentInParent<ArrivalIslandWorld>();
            foreach(var node in ordered)
            {
                if(_owner.objects.ContainsKey(node.id))continue;
                CreateLiveView(node,islandWorld);
            }
            foreach(var node in ordered)
            {
                PositionView(doc,node,_owner.objects,_owner.content);
            }
            SyncPlatformCuts(doc, ordered);
            foreach (var node in ordered)
            {
                ApplyView(doc, node, false);
                _owner.IndexAnchors(node);
            }
            Physics.SyncTransforms();
            if(_owner.objects.TryGetValue(houseId,out var houseRoot))_owner.RefreshHouseOpenings(houseRoot.GetComponentInChildren<HouseView>(true));
            _owner.Refresh();_owner.UpdateConstructionBudget();
            return true;
        }

        internal async Awaitable SynchronizeViewsAsync(bool initialLoad, System.Action<float> progress = null)
        {
            const double frameBudget = 0.003;
            double deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
            var deferredViews = initialLoad ? new List<Func<Awaitable>>() : null;
            if(!_owner.content||_owner.Session==null)return;var doc=_owner.Session.Document;_owner.Anchors=_owner.CreateAnchorResolver(doc);
            // Walk placement only appends a node or a prefab assembly. Existing views may
            // currently hold a rider, an open door or a moving rigidbody.
            var changedItem = initialLoad ? null : _owner.Session.ChangedItem;
            var editorItem = changedItem == null ? null : doc.Find(changedItem.id) as ItemNode;
            if (changedItem != null && editorItem == null && _owner.objects.Remove(changedItem.id,out var removed))
            {
                _owner.ForgetAnchors(changedItem.id);
                bool hasCuts = AffectsCuts(removed);
                var cutHouse=hasCuts ? removed.GetComponentInParent<HouseView>(true) : null;
                removed.SetActive(false);
                removed.transform.SetParent(null,true);
                IslandBuildingEditor.Destroy(removed);
                _owner.hiddenForConstruction.Remove(changedItem.id);
                if (_owner.SelectedId == changedItem.id) _owner.SelectedId = null;
                if (changedItem.Has<PlatformPart>()) _owner.SyncPlatformChain(doc,changedItem.parentId);
                if (cutHouse) _owner.RefreshHouseOpenings(cutHouse);
                else if (hasCuts) _owner.RefreshNegativeSpaces();
                _owner.Refresh(); _owner.UpdateConstructionBudget();
                return;
            }
            var assembly = initialLoad ? null : _owner.Session.ChangedAssembly;
            var added = _owner.WalkPlacementFeature.SyncNewNodesOnly || editorItem != null || assembly != null ? new HashSet<string>() : null;
            if (added != null && _owner.updatedWorldItem != null) added.Add(_owner.updatedWorldItem);
            if (added == null)
                foreach(var o in _owner.objects.Values)if(o)o.transform.SetParent(_owner.content,true);
            bool cutsChanged = added == null;
            static bool AffectsCuts(GameObject obj) => obj.GetComponentInChildren<RuntimeNegativeSpace>(true) ||
                obj.GetComponentInChildren<RuntimeCutSurface>(true);
            if (assembly != null)
            {
                foreach (var node in assembly)
                {
                    if (doc.Find(node.id)!=null || !_owner.objects.Remove(node.id,out var obj)) continue;
                    _owner.ForgetAnchors(node.id);
                    _owner.hiddenForConstruction.Remove(node.id);
                    cutsChanged |= AffectsCuts(obj);
                    obj.SetActive(false);
                    IslandBuildingEditor.Destroy(obj);
                }
            }
            else if (_owner.WalkPlacementFeature.PlacementIds == null && editorItem == null)
            {
                foreach(var id in _owner.objects.Keys.ToArray())
                {
                    var n = doc.Find(id);
                    string itemId = _owner.NodeDefinitionId(n);
                    if(n==null||_owner.objects[id].GetComponent<NodeView>().AssetId!=itemId){var o=_owner.objects[id];if(o){cutsChanged = cutsChanged || AffectsCuts(o);o.SetActive(false);IslandBuildingEditor.Destroy(o);}_owner.objects.Remove(id);_owner.ForgetAnchors(id);}
                }
            }

            var candidates = assembly != null ? assembly.Select(n=>doc.Find(n.id)).Where(n=>n!=null) :
                editorItem != null ? new BuildingNode[] { editorItem }.AsEnumerable() :
                _owner.WalkPlacementFeature.PlacementIds != null && _owner.Session.PendingAppendId is string inserted ? new[] { doc.Require(inserted) }.AsEnumerable() :
                added == null ? doc.nodes.AsEnumerable() :
                doc.nodes.Where(node => !_owner.objects.ContainsKey(node.id) || added.Contains(node.id));
            var ordered=candidates.OrderBy(node=>IslandBuildingEditor.Depth(doc,node)).ToArray();
            var islandWorld = _owner.content.GetComponentInParent<ArrivalIslandWorld>();
            int finished = 0;
            foreach(var node in ordered)if(!_owner.objects.ContainsKey(node.id))
            {
                var root = CreateLiveView(node,islandWorld);
                progress?.Invoke(.55f * ++finished / ordered.Length);
                added?.Add(node.id);
                _owner.WalkPlacementFeature.PlacementIds?.Add(node.id);
                if(initialLoad)PositionView(doc,node,_owner.objects,_owner.content);
                if (initialLoad && _owner.HandlerFor(node) is { } handler && handler.NodeKind == node.Type)
                {
                    if (handler.SyncBeforeChildren)
                        handler.SyncView(node,root,doc,_owner.Anchors);
                    var finish = handler.PrepareInitialView(root);
                    if (finish != null) deferredViews.Add(finish);
                }
                if (initialLoad && Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    await Awaitable.NextFrameAsync(_owner.destroyCancellationToken);
                    deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                }
            }
            if(!initialLoad)foreach(var node in ordered)
                if(added == null || added.Contains(node.id)) PositionView(doc,node,_owner.objects,_owner.content);
            // A leaf only affects its own platform chain. An assembly owns its root.
            if (editorItem != null || assembly != null || _owner.Session.PendingAppendId != null)
                SyncPlatformCuts(doc, ordered);
            else
                SyncPlatformCuts(doc, doc.nodes);
            foreach (var node in (added == null ? doc.nodes.AsEnumerable() : ordered))
            {
                ApplyView(doc, node, initialLoad);
                progress?.Invoke(.55f + .45f * (++finished - ordered.Length) / ordered.Length);
                if (initialLoad && Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    await Awaitable.NextFrameAsync(_owner.destroyCancellationToken);
                    deadline = Time.realtimeSinceStartupAsDouble + frameBudget;
                }
            }
            if (editorItem != null)
            {
                Physics.SyncTransforms();
                _owner.IndexAnchors(editorItem);
                _owner.negativeSpaces.RegisterPlaced(new[] { _owner.objects[editorItem.id] }, _owner.content);
                _owner.Refresh(); _owner.UpdateConstructionBudget();
                return; // PlaceAt refreshes the inspector and hierarchy after selecting the new item.
            }
            if (_owner.WalkPlacementFeature.PlacementIds != null) return; // Visibility and cutters are finalized once, after the placement is committed.
            if(doc.Find(_owner.SelectedId)==null)_owner.SelectedId=null;
            bool visibilityChanged = _owner.ApplyConstructionVisibility(false);
            Physics.SyncTransforms();
            if (cutsChanged || visibilityChanged || added.Any(id => _owner.objects.TryGetValue(id, out var obj) && AffectsCuts(obj)))
                _owner.negativeSpaces.Synchronize(_owner.objects.Values,_owner.content);
            if (initialLoad && deferredViews.Count > 0) FinishHousesAsync(deferredViews, _owner.Session);
            if (added == null) { _owner.anchorCells.Clear(); _owner.anchorOwnership.Clear(); }
            foreach (var node in ordered) _owner.IndexAnchors(node);
            _owner.Refresh();_owner.UpdateConstructionBudget();
        }
        // The playable layout is ready. Publish house meshes independently of arrival.
        async void FinishHousesAsync(List<Func<Awaitable>> views, BuildingSession owner)
        {
            var token = _owner.destroyCancellationToken;
            foreach (var finish in views)
            {
                try
                {
                    await Awaitable.NextFrameAsync(token);
                    if (_owner.Session != owner) return;
                    await finish();
                }
                catch (OperationCanceledException) { if (token.IsCancellationRequested) return; }
                catch (Exception error) { Debug.LogException(error, _owner); }
            }
        }

        void ApplyView(BuildingDocument doc, BuildingNode node, bool initialLoad)
        {
            var root = _owner.objects[node.id];
            if (node is ItemNode ordinary) root.GetComponent<NodeView>().Apply(ordinary);
            if(node is BoardwalkNode path && !path.IsRailing)
            {
                if(!root.TryGetComponent<WalkwaySurface>(out var surface))surface=root.AddComponent<WalkwaySurface>();
                surface.identity=node.id;
                surface.width=path.width;
                surface.topHeight=_owner.Anchors.SurfaceHeight(path);
                surface.knots.Clear();
                surface.knots.AddRange(_owner.Anchors.LocalPoints(path));
                surface.links.Clear();
                foreach(var point in path.points)
                    if(point.target!=null)surface.links.Add(new WalkwaySurface.Link{
                        destination=point.target.targetId,edge=point.target.anchor=="edge",gap=point.target.offset.magnitude
                    });
            }
            var handler = _owner.HandlerFor(node);
            if (initialLoad && handler && handler.NodeKind == node.Type && handler.SyncBeforeChildren) return;
            handler?.SyncView(node, root, doc, _owner.Anchors);
            if (root.TryGetComponent<GroundedPosts>(out var posts)) posts.Invalidate();
            if (node is ItemNode item && item.Get<SuspensionPart>()?.ends is { } ends)
                root.GetComponentInChildren<ISuspensionView>(true)?.BindSupports(_owner.Mounts, ends);
        }
        internal NodeView PickBorderPlant(Ray ray,float limit)
        {
            NodeView nearest=null;
            for(int i=_owner.borderPlants.Count-1;i>=0;i--)
            {
                var (node,visual)=_owner.borderPlants[i];
                if(!node || !visual)
                {
                    _owner.borderPlants[i]=_owner.borderPlants[_owner.borderPlants.Count-1];
                    _owner.borderPlants.RemoveAt(_owner.borderPlants.Count-1);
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
            var root = CreateNodeView(node, _owner.objects, _owner.content);
            var view=root.GetComponent<NodeView>();
            if(view.Definition && view.Definition.itemType=="garden-border" &&
               root.GetComponentInChildren<MeshRenderer>(true) is MeshRenderer visual)
                _owner.borderPlants.Add((view,visual));
            ResidentBuildingBindings.Bind(root,view.Definition,node.id);
            ServiceBinding.Attach(root,node);
            if(view.Definition is GardenDefinition seed)
            {
                var fixture=root.AddComponent<GardenFixture>();
                fixture.identity=node.id;
                fixture.stock=seed.stock;
            }
            VisitSpot.Bind(root,view.AssetId);
            if (world) world.InitializeEnvironmentConsumers(root);
            return root;
        }

        internal GameObject CreateNodeView(BuildingNode node, Dictionary<string,GameObject> views, Transform parent)
        {
            // Runtime identity wrapper. The model and configured components belong to its prefab.
            var root = new GameObject(_owner.DisplayName(node), typeof(NodeView));
            root.transform.SetParent(parent,false);
            var key = _owner.NodeDefinitionId(node);
            root.GetComponent<NodeView>().Bind(node.id,key,_owner.FindDefinition(key));
            // Register before invoking setup so failed placements can remove a partial view.
            views.Add(node.id,root);
            _owner.Editors.CreateView(node,root);
            return root;
        }

        internal void PositionView(BuildingDocument doc, BuildingNode node, Dictionary<string,GameObject> views, Transform container)
        {
            var parent = doc.Find(node.parentId);
            var holder = container;
            if (parent != null)
            {
                var host = views[parent.id];
                // Surface attachments use world poses. Inheriting non-uniform scale shears them.
                holder = parent.HasPart<IChildSurface>() ? host.transform.parent :
                    _owner.HandlerFor(parent)?.ChildParent(parent,host) ?? host.transform;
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
            if(views==_owner.objects && view.TryGetComponent<ShoreServicePoint>(out var endpoint))
                ServiceBinding.Connect(endpoint,node,doc,views);
            view.name = _owner.DisplayName(node);
        }

        void SyncPlatformCuts(BuildingDocument document, IEnumerable<BuildingNode> changed)
        {
            // Outlines must be updated before any parent reads its child decks.
            var affected = new HashSet<string>();
            foreach (var node in changed)
            {
                if (node is not ItemNode platform || !platform.Has<PlatformPart>() ||
                    !_owner.objects.TryGetValue(platform.id, out var root)) continue;
                root.GetComponentInChildren<RuntimeCutSurface>(true).SetOutline(platform.Get<OutlinePart>()?.shape);
                foreach (var owner in document.PlatformChain(platform.id))
                    if (!affected.Add(owner.id)) break;
            }
            foreach (var id in affected) SyncPlatformCut(document, id);
        }

        internal void SyncPlatformCut(BuildingDocument document,string id)
        {
            if (document.Find(id) is not ItemNode platform || !platform.Has<PlatformPart>() || !_owner.objects.TryGetValue(id,out var root)) return;
            var deck = root.GetComponentInChildren<RuntimeCutSurface>(true);
            var descendants=document.PlatformDescendants(id).Where(n=>_owner.objects.ContainsKey(n.id))
                .Select(n=>_owner.objects[n.id].GetComponentInChildren<RuntimeCutSurface>(true)).ToArray();
            deck.SetChildPlatforms(descendants);
            if (deck.TryGetComponent<PlatformAir>(out var air)) air.ApplyItem(platform);
            if(root.TryGetComponent<GroundedPosts>(out var posts)) posts.SetPlatformDecks(descendants);
        }
    }
}
