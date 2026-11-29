using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    public sealed class YachtNode : SpatialNode
    {
        public const string Kind = "yacht";
        public string definitionId;
        public float speed=3f;
        // Local to the marina; point zero is always the berth.
        public List<Vector3> points=new List<Vector3>{Vector3.zero,new Vector3(0,0,20),new Vector3(25,0,35),new Vector3(35,0,0)};
        public override string AssetId => definitionId;
        public override string Type => YachtNode.Kind;
        public override BuildingNode Copy()=>new YachtNode{id=id,parentId=parentId,name=name,definitionId=definitionId,transform=transform.Copy(),speed=speed,points=points.ToList()};
    }
    [Preserve] public sealed class YachtNodeCodec : SpecialNodeCodec
    {
        public override string Type => YachtNode.Kind;
        public override string[] Fields=>new[]{"definitionId","speed","points"};
        public override BuildingNode Create()=>new YachtNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> exists)
        {
            var yacht=(YachtNode)node;
            if(string.IsNullOrEmpty(yacht.definitionId)||!exists(yacht.definitionId)||yacht.points==null||yacht.points.Count<2||yacht.points.Count>100||float.IsNaN(yacht.speed)||yacht.speed<.5f||yacht.speed>10)throw new InvalidOperationException("帆船需要有效定义、2 至 100 个航点和 0.5 至 10 的速度。");
            foreach(var p in yacht.points)if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||p.sqrMagnitude>100000000)throw new InvalidOperationException("帆船航点无效。");
        }
        public override void Write(JsonWriter w,BuildingNode node){var n=(YachtNode)node;w.WritePropertyName("definitionId");w.WriteValue(n.definitionId);w.WritePropertyName("speed");w.WriteValue(n.speed);w.WritePropertyName("points");w.WriteStartArray();foreach(var p in n.points)WriteVector(w,p);w.WriteEndArray();}
        public override void Read(JObject data,BuildingNode node){var n=(YachtNode)node;n.definitionId=(string)data["definitionId"];n.speed=(float)data["speed"];if(!(data["points"] is JArray a))throw new JsonSerializationException("帆船航点无效。");n.points=a.Select(ReadVector).ToList();}
    }
}
