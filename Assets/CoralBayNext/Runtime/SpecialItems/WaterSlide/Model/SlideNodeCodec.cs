using System;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;
namespace CoralBayNext.Model.Buildings
{
    [Preserve] public sealed class SlideNodeCodec : BezierStairNodeCodec
    {
        public override string Type=>SlideNode.Kind;
        public override string[] Fields=>base.Fields.Append("definitionId").ToArray();
        public override BuildingNode Create()=>new SlideNode();
        public override void Validate(BuildingNode node,BuildingDocument document,Func<string,bool> exists)
        {
            if(!exists(node.AssetId))throw new InvalidOperationException("Unknown slide definition.");
            base.Validate(node,document,id=>id==Type || exists(id));
        }
        public override void Write(JsonWriter writer,BuildingNode node)
        {
            base.Write(writer,node);writer.WritePropertyName("definitionId");writer.WriteValue(node.AssetId);
        }
        public override void Read(JObject data,BuildingNode node)
        {
            base.Read(data,node);((SlideNode)node).definitionId=(string)data["definitionId"];
        }
    }
}