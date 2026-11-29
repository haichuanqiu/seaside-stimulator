using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;
namespace CoralBayNext.Model.Buildings
{
    public sealed class HouseBlockNode : SpatialNode
    {
        public const string Kind = "house-block";
        public string definitionId;
        public string roofMaterialId;
        public const string RoofSlot="roof";
        public const string BalconyCorner="balcony-corner";
        public Dictionary<string,string> surfaceMaterials=new Dictionary<string,string>();
        public string MaterialId(string slot)=>slot==RoofSlot ? roofMaterialId : surfaceMaterials.TryGetValue(slot,out var id) ? id : null;
        public void SetMaterial(string slot,string id)
        {
            if(slot==RoofSlot)roofMaterialId=id;
            else surfaceMaterials[slot]=id;
        }
        public int floorIndex;
        public bool coreOnly=true;
        public Vector3 dimensions = Vector3.one;
        public float frontEave = .6f, backEave = .6f;
        public float coneHeightMultiplier = 3f;
        public override string AssetId => definitionId;
        public override string Type => HouseBlockNode.Kind;
        public override BuildingNode Copy() => new HouseBlockNode { id=id, parentId=parentId, name=name, transform=transform.Copy(), definitionId=definitionId, roofMaterialId=roofMaterialId, surfaceMaterials=new Dictionary<string,string>(surfaceMaterials), floorIndex=floorIndex, coreOnly=coreOnly, dimensions=dimensions, frontEave=frontEave, backEave=backEave, coneHeightMultiplier=coneHeightMultiplier };
    }
    [Preserve] public sealed class HouseBlockNodeCodec : SpecialNodeCodec
    {
        public override string Type => HouseBlockNode.Kind;
        public override string[] Fields => new[]{"definitionId","roofMaterialId","surfaceMaterials","frontEave","backEave","floorIndex","dimensions","coreOnly","coneHeightMultiplier"};
        public override string[] OptionalFields => new[]{"roofMaterialId","surfaceMaterials"};
        public override BuildingNode Create() => new HouseBlockNode();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>child is BoardwalkNode {IsRailing:true};
        public override void Validate(BuildingNode node, BuildingDocument document, Func<string,bool> definitionExists)
        {
            var n=(HouseBlockNode)node;
            var other=document.Children(n.parentId).OfType<HouseBlockNode>().FirstOrDefault(block=>block.id!=n.id&&block.floorIndex==n.floorIndex);
            if(other!=null&&(Math.Abs(other.transform.position.y-n.transform.position.y)>.001f||Math.Abs(other.dimensions.y*other.transform.scale-n.dimensions.y*n.transform.scale)>.001f))
                throw new InvalidOperationException("同一楼层的体块必须使用相同的高度和 Y 坐标。");
            ValidateGeometry(n,definitionExists);
        }
        internal static void ValidateGeometry(HouseBlockNode n,Func<string,bool> definitionExists)
        {
            if(!(n.dimensions.x>=.1f&&n.dimensions.x<=10&&n.dimensions.y>=.1f&&n.dimensions.y<=10&&n.dimensions.z>=.1f&&n.dimensions.z<=10))throw new InvalidOperationException("房屋体块尺寸必须在 0.1 至 10 倍之间。");
            if(!(n.coneHeightMultiplier>=.1f&&n.coneHeightMultiplier<=8f))throw new InvalidOperationException("圆锥屋顶高度倍率必须在 0.1 至 8 之间。");
            float minimum=n.definitionId=="house-block-ridge"?-5f:0f;
            if(string.IsNullOrEmpty(n.definitionId)||!definitionExists(n.definitionId)||!(n.frontEave>=minimum&&n.frontEave<=5)||!(n.backEave>=minimum&&n.backEave<=5))throw new InvalidOperationException("房屋体块定义无效或屋顶控制点超出范围。");
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var surfaces=((HouseBlockNode)node).surfaceMaterials;
            if(surfaces.Count>0)
            {
                writer.WritePropertyName("surfaceMaterials");
                writer.WriteStartObject();
                foreach(var pair in surfaces.OrderBy(p=>p.Key,StringComparer.Ordinal)){writer.WritePropertyName(pair.Key);writer.WriteValue(pair.Value);}
                writer.WriteEndObject();
            }
            var n=(HouseBlockNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(n.definitionId);writer.WritePropertyName("roofMaterialId");writer.WriteValue(n.roofMaterialId??"");writer.WritePropertyName("floorIndex");writer.WriteValue(n.floorIndex);writer.WritePropertyName("coreOnly");writer.WriteValue(n.coreOnly);writer.WritePropertyName("dimensions");WriteVector(writer,n.dimensions);writer.WritePropertyName("frontEave");writer.WriteValue(n.frontEave);writer.WritePropertyName("backEave");writer.WriteValue(n.backEave);writer.WritePropertyName("coneHeightMultiplier");writer.WriteValue(n.coneHeightMultiplier);
        }
        public override void Read(JObject data,BuildingNode node)
        {
            if(data["surfaceMaterials"] is JObject surfaces)
                foreach(var pair in surfaces.Properties())((HouseBlockNode)node).surfaceMaterials[pair.Name]=(string)pair.Value;
            var n=(HouseBlockNode)node;n.definitionId=(string)data["definitionId"];n.roofMaterialId=(string)data["roofMaterialId"];n.floorIndex=(int)data["floorIndex"];n.coreOnly=(bool)data["coreOnly"];n.dimensions=ReadVector(data["dimensions"]);n.frontEave=(float)data["frontEave"];n.backEave=(float)data["backEave"];n.coneHeightMultiplier=(float)data["coneHeightMultiplier"];
        }
    }
}
