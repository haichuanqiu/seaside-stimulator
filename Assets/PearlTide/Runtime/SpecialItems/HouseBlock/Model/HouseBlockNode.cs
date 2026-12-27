using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;
namespace PearlTide.Model.Buildings
{
    public sealed class HouseBlockNode : SpatialNode, IVolumeHandles
    {
        public override bool CanAlignWith(BuildingNode other) =>
            other is HouseBlockNode block && block.parentId == parentId && block.floorIndex == floorIndex;
        public const string Kind = "house-block";
        public string definitionId;
        public string roofMaterialId;
        public const string RoofSlot="roof", WallSlot="wall", InteriorWallSlot="interiorWall", FloorSlot="floor", CeilingSlot="ceiling";
        public Dictionary<string,string> surfaceMaterials=new Dictionary<string,string>{{InteriorWallSlot,"plaster"}};
        public Dictionary<string,string> surfaceColors = new();
        public string MaterialId(string slot)=>slot==RoofSlot ? roofMaterialId : surfaceMaterials.TryGetValue(slot,out var id) ? id : null;
        public void SetMaterial(string slot,string id)
        {
            if(slot==RoofSlot)roofMaterialId=id;
            else surfaceMaterials[slot]=id;
        }
        public const float BaseOffset=.26f;
        public float GroundY=>transform.position.y+BaseOffset*dimensions.y*transform.scale;
        public Vector3 GroundPosition=>new Vector3(transform.position.x,GroundY,transform.position.z);
        public int floorIndex;
        public bool coreOnly=true;
        // Normalized local XZ outline. Ground elevation is shared by a storey.
        public Vector2[] footprint;
        public Vector3 dimensions = Vector3.one;
        public float frontEave = .6f, backEave = .6f;
        public float coneHeightMultiplier = 3f;
        public const float MinConeRadiusScale=.5f, MaxConeRadiusScale=3f;
        public float coneRadiusScale=1f;
        public bool? followRoofCeiling;
        public float frameEaveOffset;
        public float leftExtension, rightExtension,frontExtension,backExtension;
        public float ridgeRise=1f, ridgeOverhang=.5f;
        public override string AssetId => definitionId;
        public override string Type => HouseBlockNode.Kind;
        public override BuildingNode Copy() => new HouseBlockNode { id=id, parentId=parentId, transform=transform.Copy(), definitionId=definitionId, roofMaterialId=roofMaterialId, surfaceMaterials=new Dictionary<string,string>(surfaceMaterials), surfaceColors=new Dictionary<string,string>(surfaceColors), floorIndex=floorIndex, coreOnly=coreOnly, dimensions=dimensions, footprint=(Vector2[])footprint?.Clone(), frontExtension=frontExtension,backExtension=backExtension,leftExtension=leftExtension,rightExtension=rightExtension,frontEave=frontEave, backEave=backEave, coneHeightMultiplier=coneHeightMultiplier, coneRadiusScale=coneRadiusScale, ridgeRise=ridgeRise, ridgeOverhang=ridgeOverhang, frameEaveOffset=frameEaveOffset, followRoofCeiling=followRoofCeiling };
    }
    [Preserve] public sealed class HouseBlockNodeCodec : SpecialNodeCodec
    {
        public override void ValidateIndividual(BuildingNode node,BuildingDocument document,Func<string,bool> exists)
        {
            if (document.Find(node.parentId) is not HouseNode)
                throw new InvalidOperationException("Missing house for room " + node.id);
            ValidateGeometry((HouseBlockNode)node,exists);
        }
        public override string Type => HouseBlockNode.Kind;
        public override string[] Fields => new[]{"definitionId","roofMaterialId","surfaceMaterials","surfaceColors","frontEave","backEave","floorIndex","dimensions","coreOnly","coneHeightMultiplier","coneRadiusScale","footprint","ridgeRise","ridgeOverhang","leftExtension","rightExtension","frontExtension","backExtension","frameEaveOffset","followRoofCeiling","wallReturns"};
        public override string[] OptionalFields => new[]{"surfaceMaterials","surfaceColors","footprint","frontExtension","backExtension","frameEaveOffset","followRoofCeiling","wallReturns"};
        public override BuildingNode Create() => new HouseBlockNode();
        public override bool AcceptsChild(BuildingNode parent,BuildingNode child)=>child is BoardwalkNode {IsRailing:true};
        public override void Validate(BuildingNode node, BuildingDocument document, Func<string,bool> definitionExists)
        {
            var n=(HouseBlockNode)node;
            var other=document.Children(n.parentId).OfType<HouseBlockNode>().FirstOrDefault(block=>block.id!=n.id&&block.floorIndex==n.floorIndex);
            if(other!=null&&Math.Abs(other.GroundY-n.GroundY)>.001f)
                throw new InvalidOperationException("同一楼层的体块必须使用相同的地面标高。");
            ValidateGeometry(n,definitionExists);
        }
        internal static void ValidateGeometry(HouseBlockNode n,Func<string,bool> definitionExists)
        {
            if(n.footprint!=null && !HouseFootprint.Valid(n.footprint))
                throw new InvalidOperationException("房屋轮廓需要至少三个顶点，边不能交叉或重叠。");
            if(!(n.dimensions.x>=.1f&&n.dimensions.x<=10&&n.dimensions.y>=.1f&&n.dimensions.y<=10&&n.dimensions.z>=.1f&&n.dimensions.z<=10))throw new InvalidOperationException("房屋体块尺寸必须在 0.1 至 10 倍之间。");
            if(!(n.coneHeightMultiplier>=.1f&&n.coneHeightMultiplier<=8f))throw new InvalidOperationException("圆锥屋顶高度倍率必须在 0.1 至 8 之间。");
            if(!(n.coneRadiusScale>=HouseBlockNode.MinConeRadiusScale && n.coneRadiusScale<=HouseBlockNode.MaxConeRadiusScale))throw new InvalidOperationException("圆锥屋顶半径超出范围。");
            if(!(n.frameEaveOffset>=-10 && n.frameEaveOffset<=10))throw new InvalidOperationException("屋檐延伸超过范围。");
            if(!(n.ridgeRise>=.1f && n.ridgeRise<=8 && n.ridgeOverhang>=0 && n.ridgeOverhang<=5))throw new InvalidOperationException("双坡屋顶尺寸超出范围。");
            float minSide=n.definitionId is "house-block-ridge" or "house-block-pavilion" or "house-block-pergola" ? -n.ridgeOverhang : 0;
            if(!(n.frontExtension>=-n.ridgeOverhang && n.frontExtension<=5 && n.backExtension>=-n.ridgeOverhang && n.backExtension<=5 && n.leftExtension>=minSide && n.leftExtension<=5 && n.rightExtension>=minSide && n.rightExtension<=5))
                throw new InvalidOperationException("Invalid roof side extension.");
            float minimum=n.definitionId is "house-block-ridge" or "house-block-pavilion" or "house-block-aframe-1" or "house-block-aframe-2" ? -5f : 0f;
            if(string.IsNullOrEmpty(n.definitionId)||!definitionExists(n.definitionId)||!(n.frontEave>=minimum&&n.frontEave<=5)||!(n.backEave>=minimum&&n.backEave<=5))throw new InvalidOperationException("房屋体块定义无效或屋顶控制点超出范围。");
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            var shape=((HouseBlockNode)node).footprint;
            if(shape!=null)
            {
                writer.WritePropertyName("footprint");
                writer.WriteStartArray();
                foreach(var point in shape)
                {
                    writer.WriteStartArray();
                    writer.WriteValue(point.x);
                    writer.WriteValue(point.y);
                    writer.WriteEndArray();
                }
                writer.WriteEndArray();
            }
            WriteMap(writer, "surfaceColors", ((HouseBlockNode)node).surfaceColors);
            WriteMap(writer, "surfaceMaterials", ((HouseBlockNode)node).surfaceMaterials);
            var n=(HouseBlockNode)node;writer.WritePropertyName("definitionId");writer.WriteValue(n.definitionId);writer.WritePropertyName("roofMaterialId");writer.WriteValue(n.roofMaterialId??"");writer.WritePropertyName("floorIndex");writer.WriteValue(n.floorIndex);writer.WritePropertyName("coreOnly");writer.WriteValue(n.coreOnly);writer.WritePropertyName("dimensions");WriteVector(writer,n.dimensions);writer.WritePropertyName("frontEave");writer.WriteValue(n.frontEave);writer.WritePropertyName("backEave");writer.WriteValue(n.backEave);writer.WritePropertyName("coneHeightMultiplier");writer.WriteValue(n.coneHeightMultiplier);
            writer.WritePropertyName("coneRadiusScale");writer.WriteValue(n.coneRadiusScale);
            writer.WritePropertyName("ridgeRise");writer.WriteValue(n.ridgeRise);
            if(n.followRoofCeiling.HasValue){writer.WritePropertyName("followRoofCeiling");writer.WriteValue(n.followRoofCeiling.Value);}
            if(n.frameEaveOffset!=0){writer.WritePropertyName("frameEaveOffset");writer.WriteValue(n.frameEaveOffset);}
            if(n.frontExtension!=0){writer.WritePropertyName("frontExtension");writer.WriteValue(n.frontExtension);}
            if(n.backExtension!=0){writer.WritePropertyName("backExtension");writer.WriteValue(n.backExtension);}
            writer.WritePropertyName("leftExtension");writer.WriteValue(n.leftExtension);
            writer.WritePropertyName("rightExtension");writer.WriteValue(n.rightExtension);
            writer.WritePropertyName("ridgeOverhang");writer.WriteValue(n.ridgeOverhang);
        }
        static void WriteMap(JsonWriter writer, string name, Dictionary<string,string> values)
        {
            if(values.Count==0)return;
            writer.WritePropertyName(name);
            writer.WriteStartObject();
            foreach(var pair in values.OrderBy(p=>p.Key,StringComparer.Ordinal))
            {
                writer.WritePropertyName(pair.Key);
                writer.WriteValue(pair.Value);
            }
            writer.WriteEndObject();
        }
        public override void Read(JObject data,BuildingNode node)
        {
            if(data["footprint"] is JArray shape)
                ((HouseBlockNode)node).footprint=shape.Select(point=>point is JArray pair && pair.Count==2
                    ? new Vector2((float)pair[0],(float)pair[1]) : throw new JsonException("Invalid XZ vertex.")).ToArray();
            if(data["surfaceColors"] is JObject colors)
                foreach(var pair in colors.Properties())((HouseBlockNode)node).surfaceColors[pair.Name]=(string)pair.Value;
            if(data["surfaceMaterials"] is JObject surfaces)
                foreach(var pair in surfaces.Properties())((HouseBlockNode)node).surfaceMaterials[pair.Name]=(string)pair.Value;
            var n=(HouseBlockNode)node;
            n.definitionId=(string)data["definitionId"];n.roofMaterialId=(string)data["roofMaterialId"];
            n.floorIndex=(int)data["floorIndex"];n.coreOnly=(bool)data["coreOnly"];n.dimensions=ReadVector(data["dimensions"]);n.frontEave=(float)data["frontEave"];n.backEave=(float)data["backEave"];n.coneHeightMultiplier=(float)data["coneHeightMultiplier"];
            n.ridgeRise=(float)data["ridgeRise"];
            n.followRoofCeiling=(bool?)data["followRoofCeiling"];
            n.frameEaveOffset=(float?)data["frameEaveOffset"] ?? 0;
            n.frontExtension=(float?)data["frontExtension"] ?? 0; n.backExtension=(float?)data["backExtension"] ?? 0;
            n.leftExtension=(float)data["leftExtension"];
            n.rightExtension=(float)data["rightExtension"];
            n.ridgeOverhang=(float)data["ridgeOverhang"];
            n.coneRadiusScale=(float)data["coneRadiusScale"];
        }
    }
}
