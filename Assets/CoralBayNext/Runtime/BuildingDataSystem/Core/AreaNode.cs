using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    public enum AreaLayerKind { Structure, Interior, Exterior }

    public sealed class AreaNode : GroupNode
    {
        public override float? ChildPlacementHeading => heading;
        public override string Type => "area";
        public float heading;
        public override string DefaultLabel => "区域";
        public override void RotateHeading(float delta) => heading = UnityEngine.Mathf.Repeat(heading + delta,360f);
        public override BuildingNode Copy() => new AreaNode { id=id,parentId=parentId,presetId=presetId,heading=heading,shortcutTags=(string[])shortcutTags.Clone() };

        public AreaLayerNode AddLayer(BuildingDocument document,AreaLayerKind kind)
        {
            var layer=new AreaLayerNode { id=Guid.NewGuid().ToString("N"),parentId=id,
                kind=kind };
            document.nodes.Add(layer);
            return layer;
        }

        public static BuildingNode Selection(BuildingDocument doc,BuildingNode hit,string outdoorAreaId=null)
        {
            if(hit is AreaNode)return hit;
            for (var parent=doc.Find(hit.parentId);parent!=null;parent=doc.Find(parent.parentId))
                if (parent is AreaLayerNode layer && doc.Find(layer.parentId) is AreaNode area)
                    return layer.kind != AreaLayerKind.Structure || (area.id==outdoorAreaId && hit is SpatialNode) ? hit : area;
            return hit;
        }
    }

    public sealed class AreaLayerNode : GroupNode
    {
        public AreaLayerKind kind;
        public override string DefaultLabel => kind switch
        {
            AreaLayerKind.Structure => "硬装",
            AreaLayerKind.Interior => "室内软装",
            AreaLayerKind.Exterior => "室外软装",
            _ => base.DefaultLabel
        };
        public override string Type => "area-layer";
        public override BuildingNode Copy() => new AreaLayerNode { id=id,parentId=parentId,kind=kind };
    }

    [Preserve]
    public sealed class AreaCodec : SpecialNodeCodec
    {
        public override string Type => "area";
        public override string[] Fields => new[] { "heading" };
        public override bool AcceptsChild(BuildingNode parent, BuildingNode child) => child is AreaLayerNode;
        public override BuildingNode Create() => new AreaNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists)
        {
            var children=document.Children(node.id).ToArray();
            if (children.Length!=3 || !children.OfType<AreaLayerNode>().Select(layer=>layer.kind).OrderBy(kind=>kind)
                    .SequenceEqual(new[]{AreaLayerKind.Structure,AreaLayerKind.Interior,AreaLayerKind.Exterior}))
                throw new InvalidOperationException("区域需要硬装、室内和室外三个层。");
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            writer.WritePropertyName("heading");
            writer.WriteValue(((AreaNode)node).heading);
        }
        public override void Read(JObject data,BuildingNode node) => ((AreaNode)node).heading=(float)data["heading"];
    }

    [Preserve]
    public sealed class AreaLayerCodec : SpecialNodeCodec
    {
        public override string Type => "area-layer";
        public override string[] Fields => new[] { "kind" };
        public override BuildingNode Create() => new AreaLayerNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> definitionExists)
        {
            if (document.Find(node.parentId) is not AreaNode) throw new InvalidOperationException("区域层必须属于区域。");
        }
        public override bool AcceptsChild(BuildingNode parent, BuildingNode child) => true;
        public override bool AcceptsReparentedChild(BuildingNode parent, BuildingNode child) => true;
        public override bool AllowsReparenting(BuildingNode node) => false;
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            writer.WritePropertyName("kind");
            writer.WriteValue(((AreaLayerNode)node).kind.ToString());
        }
        public override void Read(JObject data,BuildingNode node) {
            var layer=(AreaLayerNode)node;
            layer.kind=Enum.Parse<AreaLayerKind>((string)data["kind"]);
        }
    }
}

