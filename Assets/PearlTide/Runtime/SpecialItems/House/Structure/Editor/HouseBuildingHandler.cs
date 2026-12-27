using UnityEngine.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using PearlTide.Model;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class HouseBuildingHandler : SpecialBuildingHandler
    {
        internal override System.Func<Awaitable> PrepareInitialView(GameObject root)
        {
            var house = root.GetComponentInChildren<HouseRoomConnectivity>(true);
            house.enabled = false;
            return async () =>
            {
                try
                {
                    if (house.gameObject.activeInHierarchy) await house.BuildInitialViewAsync();
                }
                finally { if (house) house.enabled = true; }
            };
        }

        public override string NodeKind => HouseNode.Kind;
        public override string ContainerKind => HouseFloorNode.Kind;
        public HouseDefinition houseDefinition;
        public HouseFloorNavigation houseNavigation;
        readonly Dictionary<string,HouseWallFixtureClip> cutFixtures=new();
        int cutOriginRevision=-1;
        void OnEnable(){HouseWallFixtureClip.FixtureCut+=OnFixtureCut;}
        void OnDisable(){HouseWallFixtureClip.FixtureCut-=OnFixtureCut;cutFixtures.Clear();cutOriginRevision=-1;}
        void OnFixtureCut(HouseWallFixtureClip fixture)
        {
            if(!Owner||!Owner.IsEditing||Owner.HasActivePreview||Owner.Session==null||UI is HouseEditorUI ui&&ui.HasActivePreview)return;
            var itemView=fixture.GetComponentInParent<NodeView>();var cutter=fixture.GetComponent<RuntimeNegativeSpace>();
            var wallView=cutter&&cutter.Target?cutter.Target.GetComponentInParent<NodeView>():null;
            var item=itemView?Owner.Session.Document.Find(itemView.Id) as ItemNode:null;
            var block=wallView?Owner.Session.Document.Find(wallView.Id) as HouseBlockNode:null;
            if(item==null||block==null||!(Owner.Session.Document.Find(block.parentId) is HouseNode)||!Owner.Session.Document.IsInside(item.id,block.parentId))return;
            if(UI is HouseEditorUI structureEditor&&structureEditor.IsEditingStructure(block.parentId))return;
            if(!Owner.TryGetNodeObject(item.id,out var owned)||!fixture.transform.IsChildOf(owned.transform))return;
            if(cutFixtures.Count==0)cutOriginRevision=Owner.FixtureCutRevision;
            else if(cutOriginRevision!=Owner.Session.Revision)cutOriginRevision=-1;
            cutFixtures[item.id]=fixture;
        }
        void Update()
        {
            if(cutFixtures.Count==0)return;
            var ids=new HashSet<string>();
            if(Owner && Owner.IsEditing && !Owner.HasActivePreview && Owner.Session!=null &&
                !(UI is HouseEditorUI editor && editor.HasActivePreview))
                foreach(var pair in cutFixtures)
                    if(pair.Value && pair.Value.StillCut() && Owner.TryGetNodeObject(pair.Key,out var root) &&
                        pair.Value.transform.IsChildOf(root.transform))ids.Add(pair.Key);
            cutFixtures.Clear();int origin=cutOriginRevision;cutOriginRevision=-1;
            if(ids.Count==0)return;
            try
            {
                if(UI is HouseEditorUI houseUI)houseUI.CacheClippedFixtures(ids);
                Owner.Session.ExecuteAutomatic(GameText.Get("HouseBuildingHandler.Update"),doc=>
                {
                    doc.RemoveSubtrees(ids);
                },origin);
                Owner.status.text=GameText.Get("HouseBuildingHandler.Update.2");
            }
            catch(Exception error){Debug.LogException(error,this);Owner.status.text=error.Message;}
        }
        public void RefreshFloorCuts(string houseId,int floorIndex)
        {
            if(Owner.Session==null)return;
            foreach(var floor in Owner.Session.Document.Children(houseId).OfType<HouseFloorNode>().Where(f=>f.index==floorIndex||f.index==HouseFloorNode.OutdoorIndex))
                foreach(var node in Owner.Session.Document.SubtreeIds(floor.id).Select(Owner.Session.Document.Require))
                    if(Owner.TryGetNodeObject(node.id,out var obj)&&obj)foreach(var source in obj.GetComponentsInChildren<RuntimeNegativeSpace>(true))source.RefreshTarget();
            if (Owner.TryGetNodeObject(houseId,out var houseRoot)) Owner.RefreshHouseOpenings(houseRoot.GetComponentInChildren<HouseView>(true));
        }

        public HouseDefinition Find(string id)=>Owner.catalog.FindDefinition(id) as HouseDefinition;
        public override string DefinitionId=>houseDefinition?houseDefinition.id:null;
        public override bool SupportsDefinition(string id)=>Find(id);
        public override Sprite Icon=>houseDefinition?houseDefinition.icon:null;
        public override bool AllowsContent=>true;
        public override bool CapturesDrag(UnityEngine.Vector2 pixel)=>UI is HouseEditorUI ui && ui.CapturesDrag(pixel);
        public override bool IsEditing=>UI is HouseEditorUI ui&&ui.BuildingMode;
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>parent is HouseFloorNode&&!(child is HouseNode)&&!(child is HouseFloorNode);
        public override bool CanAddChildren(BuildingNode node)=>node is HouseFloorNode;
        public override bool IsContainer(BuildingNode node)=>node is HouseNode||node is HouseFloorNode;
        public override bool CanOpenInventory(BuildingNode node)=>!(node is HouseNode);
        public override bool ShowProperties(BuildingNode node)=>!(node is HouseFloorNode);
        public override bool AllowScale(BuildingNode node)=>!(node is HouseNode);

        public override string RedirectSelection(BuildingNode node,BuildingDocument document)
        {
            if (node?.HasPart<PlatformPart>() == true)
            {
                for(var parent=document.Find(node.parentId);parent!=null;parent=document.Find(parent.parentId))
                    if(parent is HouseNode villa) return villa.id;
            }
            if(!(document.Find(node.parentId) is HouseNode house))return node.id;
            if(node is HouseBlockNode)return house.id;
            return node is ItemNode item&&Owner.catalog.Find(item.itemId) is BuildingItemDefinition definition&&definition.HasTag("structure")?house.id:node.id;
        }
        public override void RefreshActions(BuildingNode node)
        {
            if (!(UI is HouseEditorUI ui)) return;
            ui.ShowFloorActions(node is HouseFloorNode);
            if (node is HouseNode || node is HouseFloorNode) Owner.selectionActions.SetActive(false);
        }
        public override void RefreshContext(BuildingNode selected,BuildingNode ancestor)
        {
            if(UI is HouseEditorUI ui && ui.BuildingMode){ui.RefreshBuildingMode();return;}
            if(houseNavigation&&houseNavigation.bar)houseNavigation.RefreshContext();
        }
        public override bool PreparePlacement(string definitionId,BuildingNode selected,ref string parentId)
        {
            if(selected is HouseNode house){parentId=house.id;return !Find(definitionId);}
            if(string.IsNullOrEmpty(parentId)&&houseNavigation)parentId=houseNavigation.ActiveFloorId??"";
            for(var p=Owner.Session.Document.Find(parentId);p!=null;p=Owner.Session.Document.Find(p.parentId))
                if(p is HouseFloorNode floor){if(Find(definitionId)){Owner.status.text=GameText.Get("HouseBuildingHandler.PreparePlacement");return false;}if(houseNavigation)houseNavigation.Switch(floor.index);break;}
            return true;
        }
        public override bool TryResolvePlacement(BuildingDefinition definition,string parentId,RaycastHit hit,ref Vector3 position,ref float yaw,ref Vector3 dimensions,out string reason)
        {
            if(!definition||!(definition.HasTag("floor-space")||definition.HasTag("bezier-stairs")))
                return HouseWallPlacement.TryResolve(Owner,definition,parentId,hit,ref position,ref yaw,ref dimensions,out reason);
            var document=Owner.Session.Document;
            var floor=document.Find(parentId) as HouseFloorNode;
            if ((floor == null || floor.index < 0) && definition.HasTag("bezier-stairs"))
            {
                reason = null;
                return true;
            }
            var house=hit.collider?hit.collider.GetComponentInParent<HouseView>():null;
            var houseNode=house?house.GetComponentInParent<NodeView>():null;
            bool valid=floor!=null&&floor.index>=0&&houseNode&&houseNode.Id==floor.parentId
                && hit.collider.TryGetComponent<HouseVisualPart>(out var part) && part.kind == HouseVisualPartKind.Floor && part.floorIndex == floor.index && hit.normal.y > .8f;
            reason=valid?null:GameText.Get("HouseBuildingHandler.TryResolvePlacement");
            return valid;
        }
        public override bool TryGetDragPlane(BuildingNode node,Transform target,out Plane plane)
        {
            plane=default;
            if(node is ItemNode cloth && cloth.Has<CurtainPart>())
            {
                // Re-aim from the cursor even when the old support has no wall collider.
                plane=new Plane(Owner.sceneCamera.transform.forward,target.position);
                return true;
            }
            if(!(node is ItemNode item)||!Owner.catalog.Find(item.itemId)||!Owner.catalog.Find(item.itemId).HasTag("wall-mounted")||!HouseWallPlacement.TryFindWall(Owner,item,target,out var wall))return false;
            var box=wall.GetComponent<BoxCollider>();var normal=wall.transform.TransformDirection(wall.outwardNormal).normalized;
            plane=new Plane(normal,wall.transform.TransformPoint(box.center));return true;
        }
        public override bool ConstrainManipulation(BuildingNode node,Transform target)
        {
            if(!(node is ItemNode item))return true;
            var definition=Owner.catalog.Find(item.itemId);
            return !definition||!definition.HasTag("wall-mounted")||HouseWallPlacement.ClampExisting(Owner,item,target);
        }
        public override void CloseEditor(){if(UI is HouseEditorUI ui)ui.EndBuildingMode();if(houseNavigation)houseNavigation.ResetContext();}
        public override void ValidateConfiguration(){if(!houseDefinition)throw new InvalidOperationException("房屋定义缺失。");CoreDefinition(houseDefinition);}
        public override bool ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose){HouseDocumentOperations.Transform(document,node.id,pose);return true;}
        public override bool Supports(BuildingNode node)=>node is HouseNode;
        public override void CreateView(BuildingNode node, GameObject root)
        {
            var definition = (HouseDefinition)root.GetComponent<NodeView>().Definition;
            if (!definition.contentPrefab || !definition.contentPrefab.TryGetComponent<HouseView>(out _))
                throw new InvalidOperationException("房屋容器缺失 " + definition.id);
            Instantiate(definition.contentPrefab, root.transform, false);
        }
        public override Transform ChildParent(BuildingNode node,GameObject root)=>node is HouseNode?root.GetComponentInChildren<HouseView>(true).transform:root.transform;

        HouseBlockDefinition CoreDefinition(HouseDefinition house)
        {
            var handler = GetComponent<HouseBlockBuildingHandler>();
            var definition = house && house.defaultBlock && handler
                ? handler.Definition(house.defaultBlock.id) : null;
            if (!definition)
                throw new InvalidOperationException("缺少核心体块的尺寸和墙材质配置。");
            return definition;
        }

        string Build(BuildingDocument document, HouseDefinition definition, HouseBlockDefinition core,
            HouseAssembly assembly, string parentId, Vector3 position, Quaternion rotation,
            HouseAssemblyPart registeredEntrance, out string entranceId)
        {
            if (assembly.HasLayout)
                return assembly.PlaceLayout(document,parentId,new WorldPose(position,rotation.eulerAngles.y,1f),out entranceId);
            string id = Guid.NewGuid().ToString("N");
            string coreId = Guid.NewGuid().ToString("N");
            entranceId = null;
            float yaw = rotation.eulerAngles.y;
            document.nodes.Add(new HouseNode
            {
                id = id, parentId = parentId, definitionId = definition.id,
                transform = new NodeTransform { position = position, yaw = yaw }
            });
            string floorId=Guid.NewGuid().ToString("N");
            document.nodes.Add(new HouseFloorNode
            {
                id = floorId, parentId = id,
                index = 0, elevation = core.wallBase
            });
            var platform = definition.foundation;
            if (!platform || !platform.prefab) throw new InvalidOperationException("海上平台定义缺失。");
            document.nodes.Add(platform.Initialize(new ItemNode
            {
                id = Guid.NewGuid().ToString("N"), parentId = id, itemId = platform.id,
                transform = new NodeTransform { position = position, yaw = yaw }
            }));
            core.AddBlock(document,new HouseBlockNode
            {
                id = coreId, parentId = id, definitionId = core.id, roofMaterialId=core.RoofMaterial(null)?.id, coreOnly = true,
                transform = new NodeTransform { position = position, yaw = yaw }
            });
            if (assembly.parts.Length > 0)
            {
                string outdoorId=Guid.NewGuid().ToString("N");
                document.nodes.Add(new HouseFloorNode{id=outdoorId,parentId=id,index=HouseFloorNode.OutdoorIndex,elevation=0});
                foreach(var part in assembly.parts)
                {
                    var item=Owner.catalog.Find(part.itemId);
                    if(!item||!item.prefab)throw new InvalidOperationException("别墅预设物品缺失："+part.itemId);
                    if(part.floorIndex!=0&&part.floorIndex!=HouseFloorNode.OutdoorIndex)throw new InvalidOperationException("别墅预设楼层无效："+part.floorIndex);
                    string itemId=Guid.NewGuid().ToString("N");
                    var placed=new ItemNode
                    {
                        id=itemId,parentId=part.floorIndex==0?floorId:outdoorId,itemId=item.id,
                        transform=new NodeTransform{position=position+rotation*part.position,yaw=Mathf.Repeat(yaw+part.yaw,360),scale=part.scale}
                    };
                    document.nodes.Add(item.Initialize(placed));
                    if(placed.itemId==PoolAssembly.Set)PoolAssembly.Split(document,placed,Guid.NewGuid().ToString("N"));
                    if (part == registeredEntrance) entranceId = itemId;
                }
            }
            return id;
        }

        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var definition = Find(definitionId) ?? throw new InvalidOperationException("找不到房屋定义。");
            var assembly = HouseAssembly.Read(definition,Owner.WorldData);
            var core = CoreDefinition(definition);
            string id = null;
            session.Execute(GameText.Get("HouseBuildingHandler.Create"), doc => id = Build(doc, definition, core, assembly, parentId, position, Quaternion.identity, null, out _));
            return id;
        }

        public bool CanAttachToBoardwalk(BuildingDefinition definition)
        {
            if (definition is BuildingItemDefinition item) return DestinationEntrance(item);
            return definition is HouseDefinition house &&
                TryResolveEntrance(HouseAssembly.Read(house,Owner.WorldData), out _, out _, out _);
        }

        bool TryResolveEntrance(HouseAssembly assembly, out HouseAssemblyPart entrance,
            out Vector3 localPosition, out Vector3 localForward)
        {
            entrance = null;
            localPosition = localForward = Vector3.zero;

            foreach (var part in assembly.parts)
            {
                if (string.IsNullOrWhiteSpace(part.entranceAnchorId)) continue;
                if (entrance != null) return false;
                entrance = part;
            }

            if (entrance == null) return false;
            var item = Owner.catalog.Find(entrance.itemId);
            if (!item || !item.prefab || !item.HasTag("entrance") || !(entrance.scale > 0f)) return false;

            var anchorId = entrance.entranceAnchorId;
            var sockets = item.prefab.GetComponentsInChildren<IslandAnchorSocket>(true)
                .Where(socket => socket.anchorId == anchorId).ToArray();
            if (sockets.Length != 1) return false;

            var prefab = item.prefab.transform;
            var socketTransform = sockets[0].transform;
            var rotation = Quaternion.Euler(0, entrance.yaw, 0);
            localPosition = entrance.position + rotation * (prefab.InverseTransformPoint(socketTransform.position) * entrance.scale);
            localForward = Vector3.ProjectOnPlane(rotation * prefab.InverseTransformDirection(socketTransform.forward), Vector3.up);
            return localForward.sqrMagnitude >= .00001f;
        }

        static IslandAnchorSocket DestinationEntrance(BuildingItemDefinition item)
        {
            if (!item.HasTag("boardwalk-destination") || !item.prefab) return null;
            if (item.prefab.TryGetComponent<FurnishedBuildingPreset>(out var preset)) return preset.entrance;
            var sockets=item.prefab.GetComponentsInChildren<IslandAnchorSocket>(true);
            return sockets.Length==1 && !string.IsNullOrWhiteSpace(sockets[0].anchorId) ? sockets[0] : null;
        }

        public string AttachBuildingToBoardwalk(BuildingDefinition definition, string pathId, int index)
        {
            var house=definition as HouseDefinition;
            var item=definition as BuildingItemDefinition;
            HouseAssembly assembly=null;
            HouseAssemblyPart entrance=null;
            Vector3 entrancePosition, entranceForward;
            string socketId;
            if (house)
            {
                assembly=HouseAssembly.Read(house,Owner.WorldData);
                if (!TryResolveEntrance(assembly,out entrance,out entrancePosition,out entranceForward))
                    throw new InvalidOperationException("The house preset requires one registered entrance socket.");
                socketId=entrance.entranceAnchorId;
            }
            else
            {
                var socket=item ? DestinationEntrance(item) : null;
                if (!socket) throw new InvalidOperationException("The item requires a registered boardwalk entrance.");
                var root=item.prefab.transform;
                entrancePosition=root.InverseTransformPoint(socket.transform.position);
                entranceForward=Vector3.ProjectOnPlane(root.InverseTransformDirection(socket.transform.forward),Vector3.up);
                if (entranceForward.sqrMagnitude<.00001f) throw new InvalidOperationException("Invalid entrance direction.");
                socketId=socket.anchorId;
            }

            string buildingId = null;
            Owner.Session.Execute("Attach building to boardwalk", doc =>
            {
                var path = (BoardwalkNode)doc.Require(pathId);
                if (!Owner.Anchors.SupportsEntrance(path)) throw new InvalidOperationException("该路径不能连接到入口。");
                if (index != 0 && index != path.points.Count - 1)
                    throw new InvalidOperationException("Select a boardwalk endpoint.");
                if (path.points[index].target != null)
                    throw new InvalidOperationException("The boardwalk endpoint is already connected.");
                if (!Owner.TryGetNodeObject(pathId, out var root))
                    throw new InvalidOperationException("The boardwalk view is unavailable.");

                var points = Owner.Anchors.LocalPoints(path);
                var endpoint = root.transform.TransformPoint(points[index]);
                var approach = PathAnchorResolver.EndpointApproach(path,points,index);
                if (approach.sqrMagnitude <= 1e-10f)
                    throw new InvalidOperationException("The boardwalk endpoint has no horizontal direction.");

                var rotation = Quaternion.LookRotation(approach) * Quaternion.Inverse(Quaternion.LookRotation(entranceForward));
                var deckPoint = endpoint + Vector3.up * (Owner.Anchors.SurfaceHeight(path) * path.transform.scale);
                var position = deckPoint - rotation * entrancePosition;
                string entranceId;
                if (house)
                    buildingId=Build(doc,house,CoreDefinition(house),assembly,path.parentId,position,rotation,entrance,out entranceId);
                else
                    buildingId=Owner.Layout.AddAttachedItem(doc,item,path.parentId,position,rotation.eulerAngles.y,out entranceId);
                path.points[index].target = new PathAnchorReference
                {
                    targetId = entranceId, anchor = "socket", pointId = socketId
                };
            });
            return buildingId;
        }
    }
}
