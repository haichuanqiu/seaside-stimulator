using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace CoralBayNext.Model.Buildings
{
    [Serializable] public sealed class NodeTransform
    {
        public Vector3 position;
        public float yaw;
        public float scale=1;
        public NodeTransform Copy()=>new NodeTransform{position=position,yaw=yaw,scale=scale};
    }
    [JsonConverter(typeof(BuildingNodeConverter))]
    public abstract class BuildingNode
    {
        public string id,parentId;
        public abstract string Type {get;}
        public virtual string AssetId => null;
        public abstract BuildingNode Copy();
    }
    public abstract class SpatialNode:BuildingNode { public NodeTransform transform=new NodeTransform(); }
    public sealed class Opening
    {
        public Vector3 center, size;
    }

    public struct HammockEnd
    {
        public string nodeId, environmentPath;
        public Vector3 localPoint, fallback;
        public Vector3? worldPoint;

        internal void Write(JsonWriter w)
        {
            w.WriteStartObject();
            w.WritePropertyName("node"); w.WriteValue(nodeId);
            w.WritePropertyName("environment"); w.WriteValue(environmentPath);
            w.WritePropertyName("point"); SpecialNodeCodec.WriteVector(w, localPoint);
            if (worldPoint.HasValue) { w.WritePropertyName("worldPoint"); SpecialNodeCodec.WriteVector(w, worldPoint.Value); }
            w.WritePropertyName("fallback"); SpecialNodeCodec.WriteVector(w, fallback);
            w.WriteEndObject();
        }

        internal static HammockEnd Read(JToken value) => new HammockEnd {
            worldPoint = value["worldPoint"] == null ? (Vector3?)null : SpecialNodeCodec.ReadVector(value["worldPoint"]),
            nodeId = (string)value["node"], environmentPath = (string)value["environment"],
            localPoint = SpecialNodeCodec.ReadVector(value["point"]), fallback = SpecialNodeCodec.ReadVector(value["fallback"])
        };
    }

    public sealed class PassageLandingLink
    {
        public readonly string hostId, key;
        public PassageLandingLink(string hostId,string key) { this.hostId=hostId; this.key=key; }
    }

    public sealed class ItemNode:SpatialNode
    {
        public const string Kind = "item";
        public string itemId;
        public static bool SupportsCurtains(string id) => id is "villa-linen-window-curtain" or "villa-window-curtain" or "villa-glass-door-curtain";
        public bool HasCurtains => SupportsCurtains(itemId);
        public bool curtainsOpen=true;
        public string curtainWindowId;
        public Vector3 freeCurtainDimensions = Vector3.one;
        public void ReleaseCurtain()
        {
            dimensions = freeCurtainDimensions;
            curtainWindowId = null;
        }
        public Dictionary<string,string> surfaceMaterials = new(), surfaceColors = new();
        public PassageLandingLink landing;
        public override string AssetId => itemId;
        public HammockEnd[] hammockEnds;
        public Opening[] openings = Array.Empty<Opening>();
        public const string SeaPlatformId = "sea-platform";
        public float dryHeight=2f;
        public float poolWaterLevel=PoolAssembly.DefaultWaterLevel;
        public const string UnderseaPlatformId="undersea-platform";
        public PlatformOutline platformOutline;
        public Vector3 ladderStart=Vector3.zero,ladderLanding=new Vector3(0,2.4f,.9f);
        public bool IsPool => itemId==PoolAssembly.Basin;
        public bool HasFootprintHandles => IsPool || itemId=="overwater-hammock" || itemId=="glass-floor";
        public bool IsLadder => itemId=="ladder" || itemId==PoolAssembly.Ladder;
        public bool IsBezierWindow => itemId=="triangle-window";
        public bool HasEditableOutline => IsSeaPlatform || IsPool;
        public bool IsSeaPlatform => itemId == SeaPlatformId || itemId == UnderseaPlatformId;
        public bool HasDryVolume => DrainsPlatform || itemId=="house-entrance";
        public bool DrainsPlatform => itemId==UnderseaPlatformId;
        public Vector3 dimensions=Vector3.one;
        public override string Type => ItemNode.Kind;
        public override BuildingNode Copy()=>new ItemNode{id=id,parentId=parentId,transform=transform.Copy(),itemId=itemId,surfaceMaterials=new(surfaceMaterials),surfaceColors=new(surfaceColors),curtainsOpen=curtainsOpen,curtainWindowId=curtainWindowId,freeCurtainDimensions=freeCurtainDimensions,landing=landing,poolWaterLevel=poolWaterLevel,dryHeight=dryHeight,ladderStart=ladderStart,ladderLanding=ladderLanding,platformOutline=platformOutline?.Copy(),dimensions=dimensions,hammockEnds=(HammockEnd[])hammockEnds?.Clone(),openings=openings.Select(o=>new Opening{center=o.center,size=o.size}).ToArray()};
    }
    public class GroupNode:BuildingNode
    {
        public const string Kind = "group";
        public string presetId;
        public string[] shortcutTags = Array.Empty<string>();
        public override string Type => GroupNode.Kind;
        public override BuildingNode Copy()=>new GroupNode{id=id,parentId=parentId,presetId=presetId,shortcutTags=shortcutTags.ToArray()};
    }
    public sealed class BuildingNodeConverter:JsonConverter
    {
        public override bool CanConvert(Type type)=>typeof(BuildingNode).IsAssignableFrom(type);
        public override void WriteJson(JsonWriter writer,object value,JsonSerializer serializer)
        {
            var node=(BuildingNode)value;var codec=SpecialNodeCodecs.Find(node.Type);
            if(!(node is ItemNode)&&!(node is GroupNode)&&codec==null)throw new JsonSerializationException("未知节点类型："+node.Type);
            writer.WriteStartObject();writer.WritePropertyName("type");writer.WriteValue(node.Type);
            writer.WritePropertyName("id");writer.WriteValue(node.id);writer.WritePropertyName("parentId");writer.WriteValue(node.parentId??"");
            if(node is SpatialNode spatial){writer.WritePropertyName("transform");writer.WriteStartObject();writer.WritePropertyName("position");SpecialNodeCodec.WriteVector(writer,spatial.transform.position);writer.WritePropertyName("yaw");writer.WriteValue(spatial.transform.yaw);writer.WritePropertyName("scale");writer.WriteValue(spatial.transform.scale);writer.WriteEndObject();}
            if(node is ItemNode item){writer.WritePropertyName("itemId");writer.WriteValue(item.itemId);if(item.IsPool){writer.WritePropertyName("poolWaterLevel");writer.WriteValue(item.poolWaterLevel);}if(item.HasDryVolume){writer.WritePropertyName("dryHeight");writer.WriteValue(item.dryHeight);}if(item.landing!=null){writer.WritePropertyName("landing");new JObject { ["hostId"]=item.landing.hostId, ["key"]=item.landing.key }.WriteTo(writer);}if(item.IsLadder){writer.WritePropertyName("ladderStart");SpecialNodeCodec.WriteVector(writer,item.ladderStart);writer.WritePropertyName("ladderLanding");SpecialNodeCodec.WriteVector(writer,item.ladderLanding);}if(item.platformOutline!=null){writer.WritePropertyName("platformOutline");item.platformOutline.Encode().WriteTo(writer);}if(item.dimensions!=Vector3.one){writer.WritePropertyName("dimensions");SpecialNodeCodec.WriteVector(writer,item.dimensions);}if(item.openings.Length>0){writer.WritePropertyName("openings");writer.WriteStartArray();foreach(var opening in item.openings){writer.WriteStartObject();writer.WritePropertyName("center");SpecialNodeCodec.WriteVector(writer,opening.center);writer.WritePropertyName("size");SpecialNodeCodec.WriteVector(writer,opening.size);writer.WriteEndObject();}writer.WriteEndArray();}}
            if (node is ItemNode finished)
            {
                if (finished.surfaceMaterials.Count > 0) { writer.WritePropertyName("surfaceMaterials"); serializer.Serialize(writer,finished.surfaceMaterials); }
                if (finished.surfaceColors.Count > 0) { writer.WritePropertyName("surfaceColors"); serializer.Serialize(writer,finished.surfaceColors); }
            }
            if (node is ItemNode { curtainWindowId: not null } curtain)
            {
                writer.WritePropertyName("curtainWindow"); writer.WriteValue(curtain.curtainWindowId);
                writer.WritePropertyName("freeCurtainDimensions"); SpecialNodeCodec.WriteVector(writer,curtain.freeCurtainDimensions);
            }
            if (node is ItemNode { HasCurtains: true } window)
            {
                writer.WritePropertyName("curtainsOpen");
                writer.WriteValue(window.curtainsOpen);
            }
            if (node is ItemNode bed && bed.hammockEnds != null)
            {
                writer.WritePropertyName("hammockEnds"); writer.WriteStartArray();
                foreach (var end in bed.hammockEnds) end.Write(writer);
                writer.WriteEndArray();
            }
            if (node is GroupNode preset && !string.IsNullOrEmpty(preset.presetId))
            {
                writer.WritePropertyName("presetId"); writer.WriteValue(preset.presetId);
            }
            if (node is GroupNode group && group.shortcutTags.Length > 0)
            {
                writer.WritePropertyName("shortcutTags");
                serializer.Serialize(writer,group.shortcutTags);
            }
            codec?.Write(writer,node);writer.WriteEndObject();
        }
        public override object ReadJson(JsonReader reader,Type type,object existing,JsonSerializer serializer)
        {
            var data=JObject.Load(reader);string kind=(string)data["type"];var codec=SpecialNodeCodecs.Find(kind);
            BuildingNode node=kind=="item"?(BuildingNode)new ItemNode():kind=="group"?new GroupNode():codec?.Create();
            if(node==null)throw new JsonSerializationException("未知节点类型："+kind);
            var allowed=new HashSet<string>{"type","id","parentId"};if(node is SpatialNode)allowed.Add("transform");if(node is ItemNode){allowed.Add("itemId");allowed.Add("platformOutline");allowed.Add("ladderStart");allowed.Add("ladderLanding");allowed.Add("dimensions");allowed.Add("openings");allowed.Add("hammockEnds");}if(codec!=null)allowed.UnionWith(codec.Fields);
            if (node is ItemNode finished)
            {
                if (data.TryGetValue("surfaceMaterials",out var materials)) { allowed.Add("surfaceMaterials"); finished.surfaceMaterials=materials.ToObject<Dictionary<string,string>>() ?? throw new JsonSerializationException("Invalid surface materials."); }
                if (data.TryGetValue("surfaceColors",out var colors)) { allowed.Add("surfaceColors"); finished.surfaceColors=colors.ToObject<Dictionary<string,string>>() ?? throw new JsonSerializationException("Invalid surface colors."); }
            }
            if(node is ItemNode pool && data.TryGetValue("poolWaterLevel",out var level)){allowed.Add("poolWaterLevel");pool.poolWaterLevel=(float)level;}
            if(node is ItemNode platform && data.TryGetValue("dryHeight",out var height)){allowed.Add("dryHeight"); platform.dryHeight=Mathf.Max(.05f,(float)height);}
            if (node is ItemNode curtain && data.TryGetValue("curtainWindow",out var host))
            {
                allowed.Add("curtainWindow"); allowed.Add("freeCurtainDimensions");
                curtain.curtainWindowId = (string)host;
                curtain.freeCurtainDimensions = SpecialNodeCodec.ReadVector(data["freeCurtainDimensions"]);
            }
            if (node is ItemNode attached && data.TryGetValue("landing",out var landing)) { allowed.Add("landing"); attached.landing=new PassageLandingLink((string)landing["hostId"],(string)landing["key"]); }
            if (node is ItemNode window && ItemNode.SupportsCurtains((string)data["itemId"]) && data.TryGetValue("curtainsOpen",out var curtains))
            {
                allowed.Add("curtainsOpen");
                window.curtainsOpen = (bool)curtains;
            }
            if (node is GroupNode preset && data.TryGetValue("presetId",out var source))
            {
                allowed.Add("presetId"); preset.presetId = (string)source;
            }
            if(data.Properties().Any(p=>!allowed.Contains(p.Name) && !(node is GroupNode && p.Name=="shortcutTags"))||allowed.Any(k=>data[k]==null&&!(codec?.OptionalFields.Contains(k)??false)&&!(node is ItemNode&&(k=="ladderStart"||k=="ladderLanding"||k=="platformOutline"||k=="dimensions"||k=="openings"||k=="hammockEnds"))))throw new JsonSerializationException("节点字段缺失或不属于该类型。");
            node.id=(string)data["id"];node.parentId=(string)data["parentId"];
            if(node is SpatialNode spatial)
            {
                var t=data["transform"] as JObject;if(t==null||t.Count!=3||t["yaw"]==null||t["scale"]==null)throw new JsonSerializationException("变换字段无效。");
                spatial.transform=new NodeTransform{position=SpecialNodeCodec.ReadVector(t["position"]),yaw=(float)t["yaw"],scale=(float)t["scale"]};
            }
            if(node is ItemNode item){item.itemId=(string)data["itemId"];if(data["ladderStart"]!=null)item.ladderStart=SpecialNodeCodec.ReadVector(data["ladderStart"]);if(data["ladderLanding"]!=null)item.ladderLanding=SpecialNodeCodec.ReadVector(data["ladderLanding"]);if(data["platformOutline"]!=null)item.platformOutline=PlatformOutline.Decode(data["platformOutline"]);item.dimensions=data["dimensions"]==null?Vector3.one:SpecialNodeCodec.ReadVector(data["dimensions"]);if(data["openings"] is JArray openings)item.openings=openings.Select(o=>new Opening{center=SpecialNodeCodec.ReadVector(o["center"]),size=SpecialNodeCodec.ReadVector(o["size"])}).ToArray();}
            if (node is ItemNode bed && data["hammockEnds"] is JArray ends)
            {
                if (ends.Count is < 1 or > 2) throw new JsonSerializationException("Invalid number of suspension points.");
                bed.hammockEnds = ends.Select(HammockEnd.Read).ToArray();
            }
            if (node is GroupNode group && data.TryGetValue("shortcutTags",out var tags))
                group.shortcutTags = tags.ToObject<string[]>(serializer) ?? Array.Empty<string>();
            codec?.Read(data,node);
            return node;
        }
    }

    public sealed partial class BuildingDocument
    {
        public int version=1;
        public string documentId=Guid.NewGuid().ToString("N");
        public List<BuildingNode> nodes=new List<BuildingNode>();
        // Only committed documents are indexed. Transaction candidates remain freely editable.
        Dictionary<string,BuildingNode> byId;
        Dictionary<string,HashSet<BuildingNode>> children;
        Dictionary<string,int> slots;
        Dictionary<string,HashSet<string>> users;
        // A transaction is mutable, so these indexes exist only for the duration of validation.
        Dictionary<string,BuildingNode> validationById;
        Dictionary<string,List<BuildingNode>> validationChildren;
        public void IndexCommitted()
        {
            byId = new(); children = new(); users = new(); slots = new();
            for (int i=0;i<nodes.Count;i++) slots.Add(nodes[i].id,i);
            foreach (var node in nodes) IndexNode(node);
        }
        static IEnumerable<string> References(BuildingNode node)
        {
            if (node is BezierStairNode stair)
            {
                if (stair.startAnchor != null) yield return stair.startAnchor.hostId;
                if (stair.endAnchor != null) yield return stair.endAnchor.hostId;
            }
            if (node is BoardwalkNode path)
            {
                if (path.curve is OffsetBezierPath { fittedToEdge:true } fit) yield return fit.edgeHostId;
                foreach (var point in path.points) if (point.target != null) yield return point.target.targetId;
            }
            if (node is ItemNode { curtainWindowId: {} window }) yield return window;
            if (node is ItemNode {landing: { } link}) yield return link.hostId;
            if (node is ItemNode item && item.hammockEnds != null)
                foreach (var end in item.hammockEnds) yield return end.nodeId;
        }
        void IndexNode(BuildingNode node)
        {
            byId.Add(node.id,node);
            string parent = node.parentId ?? "";
            if (!children.TryGetValue(parent,out var siblings)) children[parent] = siblings = new();
            siblings.Add(node);
            foreach (var target in References(node))
            {
                if (string.IsNullOrEmpty(target)) continue;
                if (!users.TryGetValue(target,out var set)) users[target] = set = new();
                set.Add(node.id);
            }
        }
        public HashSet<string> SubtreeIds(string root)
        {
            Require(root);
            var result = new HashSet<string>();
            var pending = new Stack<string>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                string id = pending.Pop();
                if (!result.Add(id)) continue;
                foreach (var child in Children(id)) pending.Push(child.id);
            }
            return result;
        }
        public IEnumerable<string> ReferencingNodes(string target) =>
            users.TryGetValue(target,out var found) ? found : Enumerable.Empty<string>();

        public bool IsIndependentLeaf(string id) => byId != null && byId.ContainsKey(id) &&
            !children.ContainsKey(id) && !users.ContainsKey(id);
        // Mutate a private save replica; callers own the supplied copy of the node.
        public void ApplySavedItem(ItemNode item,bool insert)
        {
            if (byId == null) IndexCommitted();
            if (insert) InsertItem(item);
            else RemoveItem((ItemNode)Require(item.id));
        }
        internal void InsertItem(BuildingNode item)
        {
            // Packed storage: IDs are stable, array positions are deliberately unordered.
            slots.Add(item.id,nodes.Count);
            nodes.Add(item);
            IndexNode(item);
        }
        internal void RemoveItem(BuildingNode item)
        {
            int slot=slots[item.id];
            int last=nodes.Count-1;
            if (slot!=last)
            {
                var moved=nodes[last];
                nodes[slot]=moved;
                slots[moved.id]=slot;
            }
            nodes.RemoveAt(last);
            slots.Remove(item.id);
            byId.Remove(item.id);
            var parent = item.parentId ?? "";
            var siblings = children[parent];
            siblings.Remove(item);
            if (siblings.Count == 0) children.Remove(parent);
            foreach (var target in References(item))
                if (!string.IsNullOrEmpty(target) && users.TryGetValue(target,out var set))
                {
                    set.Remove(item.id);
                    if (set.Count == 0) users.Remove(target);
                }
        }
        public BuildingNode Find(string id) => string.IsNullOrEmpty(id) ? null :
            validationById != null ? (validationById.TryGetValue(id,out var validated) ? validated : null) :
            byId == null ? nodes.Find(n=>n.id==id) : byId.TryGetValue(id,out var node) ? node : null;
        public BuildingNode Require(string id)=>Find(id)??throw new InvalidOperationException("找不到节点。");
        public IEnumerable<BuildingNode> Children(string parent)=> validationChildren != null ?
            (validationChildren.TryGetValue(parent ?? "",out var validated) ? validated : Enumerable.Empty<BuildingNode>()) :
            children == null ? nodes.Where(n=>(n.parentId??"")== (parent??"")) :
            children.TryGetValue(parent ?? "",out var siblings) ? siblings : Enumerable.Empty<BuildingNode>();
        public BuildingDocument Copy()=>new BuildingDocument{version=version,documentId=documentId,nodes=nodes.Select(n=>n.Copy()).ToList()};
        public WorldPose World(string id)
        {
            var n=Require(id);if(n is SpatialNode item)return new WorldPose(item.transform.position,item.transform.yaw,item.transform.scale);
            return new WorldPose(Center(id),0,1);
        }
        public float? PlacementHeading(string parent)
        {
            for (var node = Find(parent); node != null; node = Find(node.parentId))
            {
                if (node is HouseNode house) return house.transform.yaw;
                if (node is AreaNode area) return area.heading;
            }
            return null;
        }

        void RotateAreaHeadings(string root, float delta)
        {
            if (delta == 0f) return;
            foreach (var area in nodes.OfType<AreaNode>())
                if (IsInside(area.id, root)) area.heading = Mathf.Repeat(area.heading + delta, 360f);
        }
        public void RemoveNodes(ISet<string> removed)
        {
            foreach (var item in nodes.OfType<ItemNode>())
                {
                if (item.landing != null && removed.Contains(item.landing.hostId)) item.landing=null;
                if (item.curtainWindowId != null && removed.Contains(item.curtainWindowId)) item.ReleaseCurtain();
            }
            nodes.RemoveAll(node=>removed.Contains(node.id));
        }

        public ItemNode LandingOccupant(string passageId,string key) =>
            nodes.OfType<ItemNode>().FirstOrDefault(item=>item.landing?.hostId==passageId && item.landing.key==key);

        public void SetWorld(string id,WorldPose pose)
        {
            if (Require(id) is not SpatialNode item) throw new InvalidOperationException("节点没有空间变换。");
            if (item is ItemNode { HasEditableOutline:true } || item is HouseNode)
            {
                var origin = item.transform;
                float ratio = pose.Scale/origin.scale, delta = pose.Yaw-origin.yaw;
                var rotation = Quaternion.Euler(0,delta,0);
                RotateAreaHeadings(id,delta);
                foreach (var child in ItemsIn(id))
                {
                    if (child.id==id) continue;
                    child.transform.position = pose.Position + rotation*((child.transform.position-origin.position)*ratio);
                    child.transform.yaw = Mathf.Repeat(child.transform.yaw+delta,360);
                    child.transform.scale *= ratio;
                }
            }
            item.transform.position=pose.Position;
            item.transform.yaw=Mathf.Repeat(pose.Yaw,360);
            item.transform.scale=pose.Scale;
        }
        public bool IsInside(string id,string ancestor){for(var n=Find(id);n!=null;n=Find(n.parentId))if(n.id==ancestor)return true;return false;}
        public IEnumerable<ItemNode> PlatformDescendants(string id)
        {
            foreach (var node in Children(id))
            {
                if (node is not ItemNode { IsSeaPlatform:true } platform) continue;
                yield return platform;
                foreach (var descendant in PlatformDescendants(platform.id)) yield return descendant;
            }
        }

        public IEnumerable<ItemNode> PlatformChain(string id)
        {
            for (var node=Find(id); node is ItemNode { IsSeaPlatform:true } platform; node=Find(platform.parentId))
                yield return platform;
        }

        public IEnumerable<SpatialNode> ItemsIn(string group)=>nodes.OfType<SpatialNode>().Where(n=>IsInside(n.id,group));
        public Vector3 Center(string group){var items=ItemsIn(group).ToArray();return items.Length==0?Vector3.zero:items.Aggregate(Vector3.zero,(sum,item)=>sum+item.transform.position)/items.Length;}
        public void TransformGroup(string id,Vector3 position,float yaw,float scale)
        {
            if(!(Require(id) is GroupNode))throw new InvalidOperationException("目标不是普通层级。");var items=ItemsIn(id).ToArray();if(items.Length==0)throw new InvalidOperationException("空层级没有中心点。");
            if(!Finite(scale)||scale<=0)throw new InvalidOperationException("缩放必须大于零。");var center=Center(id);var rotation=Quaternion.Euler(0,yaw,0);
            foreach(var item in items){item.transform.position=position+rotation*((item.transform.position-center)*scale);item.transform.yaw=Mathf.Repeat(item.transform.yaw+yaw,360);item.transform.scale*=scale;}
            RotateAreaHeadings(id,yaw);
        }
        static bool AcceptsChild(BuildingNode parent,BuildingNode child)=>
            parent is AreaNode ? child is AreaLayerNode : parent is GroupNode || (parent is ItemNode { itemId:"restaurant-deck" } && (child is BezierStairNode || child is BoardwalkNode {IsRailing:false})) || (parent is ItemNode { IsSeaPlatform:true } && child is ItemNode { IsSeaPlatform:true }) ||
                (parent is ItemNode {IsPool:true} && child is ItemNode {IsLadder:true}) ||
                (parent is ItemNode { HasEditableOutline:true } && child is BoardwalkNode { IsRailing:true }) || parent!=null&&(SpecialNodeCodecs.Find(parent.Type)?.AcceptsChild(parent,child)??false);
        static bool AcceptsReparentedChild(BuildingNode parent,BuildingNode child)=>
            parent is AreaNode ? false : parent is GroupNode||parent!=null&&(SpecialNodeCodecs.Find(parent.Type)?.AcceptsReparentedChild(parent,child)??false);
        public void Reparent(string id,string parent)
        {
            if(!string.IsNullOrEmpty(parent)&&!AcceptsReparentedChild(Require(parent),Require(id)))throw new InvalidOperationException("目标层级不能接收此节点。");
            if(SpecialNodeCodecs.Find(Require(id).Type)?.AllowsReparenting(Require(id))==false)throw new InvalidOperationException("此节点不能调整所属层级。");
            for(var p=Find(parent);p!=null;p=Find(p.parentId))if(p.id==id)throw new InvalidOperationException("层级不能包含自身。");
            Require(id).parentId=parent??"";
        }
        void ValidateNode(BuildingNode n, Func<string,bool> itemExists,bool checkSiblings=true)
        {
                if (n is ItemNode { landing: {} link } entrance &&
                    (Find(link.hostId) is not ItemNode {itemId:"restaurant-deck"} ||
                     link.key is not ("lower" or "upper") || LandingOccupant(link.hostId,link.key)!=entrance))
                    throw new InvalidOperationException("廊道连接无效或端点重复占用。");
                if(n is SpatialNode spatial){var t=spatial.transform;if(t==null||!Finite(t.position.x)||!Finite(t.position.y)||!Finite(t.position.z)||!Finite(t.yaw)||!Finite(t.scale)||t.scale<.01f||t.scale>100)throw new InvalidOperationException("物品变换无效。");}
                if(n is ItemNode { platformOutline: not null } shaped && ((!shaped.HasEditableOutline && !shaped.IsBezierWindow) || shaped.platformOutline.sides.Length!=(shaped.IsBezierWindow?3:4) || !shaped.platformOutline.Valid())) throw new InvalidOperationException("平台轮廓需要闭合，边缘不能相交。");
                if(n is ItemNode { IsLadder:true } ladder)
                {
                    float minRise=ladder.itemId==PoolAssembly.Ladder ? .1f : .25f;
                    if(!(ladder.ladderLanding.y-ladder.ladderStart.y>=minRise) ||
                        !(ladder.ladderStart.sqrMagnitude<10000 && ladder.ladderLanding.sqrMagnitude<10000))
                        throw new InvalidOperationException($"梯子落点必须高出起点 {minRise} 米。");
                }
                if(n is ItemNode {IsPool:true} pool && !(pool.poolWaterLevel>=PoolAssembly.Floor && pool.poolWaterLevel<=PoolAssembly.Rim))throw new InvalidOperationException("水位应在池底和池沿之间。");
                if(n is ItemNode sized&&(!Finite(sized.dimensions.x)||!Finite(sized.dimensions.y)||!Finite(sized.dimensions.z)||sized.dimensions.x<=0f||sized.dimensions.y<=0f||sized.dimensions.z<=0f||sized.dimensions.x>10||sized.dimensions.y>10||sized.dimensions.z>10))throw new InvalidOperationException("物品各轴缩放须大于零且不超过 10。");
                if(n is ItemNode item&&(string.IsNullOrEmpty(item.itemId)||!itemExists(item.itemId)))throw new InvalidOperationException("物品定义不存在："+item.itemId);
                if(!checkSiblings && n is HouseBlockNode block)HouseBlockNodeCodec.ValidateGeometry(block,itemExists);
                else if(!checkSiblings && n is HouseNode house)
                {
                    if(string.IsNullOrEmpty(house.definitionId)||!itemExists(house.definitionId))throw new InvalidOperationException("房屋定义不存在。");
                }
                else SpecialNodeCodecs.Find(n.Type)?.Validate(n,this,itemExists);
        }

        internal void ValidateNewItem(ItemNode item, Func<string,bool> exists)
        {
            if (nodes.Count >= 2000 || string.IsNullOrWhiteSpace(item.id) || Find(item.id) != null)
                throw new InvalidOperationException("Invalid new item or island capacity reached.");
            ValidateNode(item, exists);
            if (item.transform.position.sqrMagnitude > 100000000)
                throw new InvalidOperationException("Position outside island bounds.");
            var parent = string.IsNullOrEmpty(item.parentId) ? null : Require(item.parentId);
            if (parent != null && !AcceptsChild(parent, item))
                throw new InvalidOperationException("Invalid placement parent.");
            int depth = 1;
            for (; parent != null; parent = Find(parent.parentId))
                if (++depth > 64) throw new InvalidOperationException("Placement hierarchy too deep.");
        }

        public void Validate(Func<string,bool> itemExists)
        {
            if(version!=1||string.IsNullOrWhiteSpace(documentId)||nodes==null||nodes.Count>2000)throw new InvalidOperationException("布局版本或结构无效。");
            var ids=new Dictionary<string,BuildingNode>();var childIndex=new Dictionary<string,List<BuildingNode>>();foreach(var n in nodes)
            {
                if(n==null||string.IsNullOrWhiteSpace(n.id)||ids.ContainsKey(n.id))throw new InvalidOperationException("节点无效或 ID 重复。");
                ids.Add(n.id,n);
                var parent=n.parentId??"";
                if(!childIndex.TryGetValue(parent,out var siblings))childIndex[parent]=siblings=new List<BuildingNode>();
                siblings.Add(n);
            }
            var previousIds=validationById;var previousChildren=validationChildren;
            validationById=ids;validationChildren=childIndex;
            try
            {
                foreach(var n in nodes)ValidateNode(n,itemExists);
                foreach(var n in nodes){if(!string.IsNullOrEmpty(n.parentId)&&!AcceptsChild(Find(n.parentId),n))throw new InvalidOperationException("父层级无效。");var visited=new HashSet<string>();for(var p=n;p!=null;p=Find(p.parentId))if(!visited.Add(p.id)||visited.Count>64)throw new InvalidOperationException("层级循环或过深。");var pose=World(n.id);if(!Finite(pose.Scale)||pose.Scale<.001f||pose.Scale>1000||pose.Position.sqrMagnitude>100000000)throw new InvalidOperationException("世界变换超出范围。");}
                AnchorReferenceValidation.Validate(this);
            }
            finally {validationById=previousIds;validationChildren=previousChildren;}
        }
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
    }
}




