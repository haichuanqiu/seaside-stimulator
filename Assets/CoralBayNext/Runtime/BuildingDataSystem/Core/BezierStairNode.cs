using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    public sealed class BezierStairNode : SpatialNode
    {
        public const string DefinitionId = "bezier-stairs";
        public Vector3[] points = { Vector3.zero, new Vector3(0, 1, 2.5f), new Vector3(2.5f, 2, 5), new Vector3(5, 3, 5) };
        public float width = 1.5f;
        public override string Type => DefinitionId;

        public override BuildingNode Copy() => new BezierStairNode
        {
            id = id, parentId = parentId, name = name, transform = transform.Copy(),
            points = (Vector3[])points.Clone(), width = width
        };

        public static BezierStairNode FromItem(ItemNode item)
        {
            var stair = new BezierStairNode
            {
                id = item.id, parentId = item.parentId, name = item.name,
                transform = item.transform.Copy(), width = 1.5f * item.dimensions.x
            };
            for (int i = 0; i < stair.points.Length; i++)
                stair.points[i] = Vector3.Scale(stair.points[i], item.dimensions);
            return stair;
        }
    }

    [Preserve]
    public sealed class BezierStairNodeCodec : SpecialNodeCodec
    {
        public override string Type => BezierStairNode.DefinitionId;
        public override string[] Fields => new[] { "points", "width" };
        public override BuildingNode Create() => new BezierStairNode();

        public override void Write(JsonWriter writer, BuildingNode node)
        {
            var stair = (BezierStairNode)node;
            writer.WritePropertyName("points");
            writer.WriteStartArray();
            foreach (var point in stair.points) WriteVector(writer, point);
            writer.WriteEndArray();
            writer.WritePropertyName("width");
            writer.WriteValue(stair.width);
        }

        public override void Read(JObject data, BuildingNode node)
        {
            var stair = (BezierStairNode)node;
            stair.points = ((JArray)data["points"]).Select(ReadVector).ToArray();
            stair.width = (float)data["width"];
        }

        public override void Validate(BuildingNode node, BuildingDocument document, Func<string, bool> definitionExists)
        {
            var stair = (BezierStairNode)node;
            if (!definitionExists(Type) || stair.points.Length != 4 ||
                !(stair.width >= 0.25f && stair.width <= 20f) ||
                stair.points.Any(p => !(p.sqrMagnitude <= 10000f)))
                throw new InvalidOperationException("楼梯曲线参数无效。");
        }
    }
}
