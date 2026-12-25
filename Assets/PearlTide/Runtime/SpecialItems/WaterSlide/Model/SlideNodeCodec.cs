using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;
namespace PearlTide.Model.Buildings
{
    [Preserve] public sealed class SlideNodeCodec : BezierStairNodeCodec
    {
        public override string Type=>SlideNode.Kind;
        public override string[] Fields=>base.Fields.Append("definitionId").Append("pinnedHeights").ToArray();
        public override string[] OptionalFields=>base.OptionalFields.Append("pinnedHeights").ToArray();
        public override BuildingNode Create()=>new SlideNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> exists)
        {
            if(!exists(node.AssetId))throw new InvalidOperationException("Unknown slide definition.");
            base.Validate(node,document,id=>id==Type || exists(id));
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            base.Write(writer,node);writer.WritePropertyName("definitionId");writer.WriteValue(node.AssetId);
            var points=((SlideNode)node).path.Points;
            if(points.Any(p=>p.heightPinned))
            {
                writer.WritePropertyName("pinnedHeights");
                new JArray(points.Select(p=>p.heightPinned)).WriteTo(writer);
            }
        }
        public override void Read(JObject data,BuildingNode node)
        {
            base.Read(data,node);((SlideNode)node).definitionId=(string)data["definitionId"];
            if(data["pinnedHeights"] is JToken pins)
            {
                var points=((SlideNode)node).path.Points;
                if(pins is not JArray list || list.Count!=points.Count || list.Any(t=>t.Type!=JTokenType.Boolean))
                    throw new JsonSerializationException("Invalid slide heights.");
                for(int i=1;i<points.Count-1;i++)points[i].heightPinned=(bool)list[i];
            }
        }
    }
}
