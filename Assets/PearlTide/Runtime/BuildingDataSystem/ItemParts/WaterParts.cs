using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace PearlTide.Model.Buildings
{

    public interface IFootprintHandles { }
    public interface IVolumeHandles { }

    // Implement only when changing the outline also affects attached objects.
    public interface IShapeAssembly
    {
        void EditShape(BuildingDocument document, ItemNode owner, Action edit);
    }
    public interface IChildSurface { }

    public abstract class OutlinePart : ItemPart
    {
        public PlatformOutline shape;
        public override Type Family => typeof(OutlinePart);
        protected virtual int Sides => 4;

        public override ItemPart Copy()
        {
            var copy = (OutlinePart)base.Copy();
            copy.shape = shape?.Copy();
            return copy;
        }

        public override void Validate(ItemNode item, BuildingDocument document)
        {
            if (shape != null && (shape.sides.Length != Sides || !shape.Valid()))
                throw new InvalidOperationException("轮廓需要闭合，边缘不能相交。");
        }

        public override void Write(JsonWriter writer)
        {
            if (shape == null) return;
            writer.WritePropertyName("shape");
            shape.Encode().WriteTo(writer);
        }

        public override void Read(JObject data)
        {
            Fields(data,"shape");
            shape = data["shape"] == null ? null : PlatformOutline.Decode(data["shape"]);
        }
    }

    [Preserve, ItemPartKey("furniture-path")]
    public sealed class FurniturePathPart : OutlinePart
    {
        protected override int Sides => 1;
        public const float MinWidth=.52f, MaxWidth=1.6f;
        public const float DefaultWidth=.84f;
        public float width=DefaultWidth;
        public FurniturePathPart() => shape=PlatformOutline.OpenPath();
        public override void Write(JsonWriter writer)
        {
            base.Write(writer);
            writer.WritePropertyName("width");
            writer.WriteValue(width);
        }
        public override void Read(JObject data)
        {
            width=(float)data["width"];
            data.Remove("width");
            base.Read(data);
        }
        public override void Validate(ItemNode item,BuildingDocument document)
        {
            if(shape==null || !shape.IsOpen || !shape.Valid() || !(width>=MinWidth && width<=MaxWidth))
                throw new InvalidOperationException("Invalid furniture path.");
        }
    }

    public abstract class DeckPart : OutlinePart, IChildSurface, IFootprintHandles
    {
        public override bool Accepts(BuildingNode child) => child is BoardwalkNode { IsRailing:true };
    }

    [Preserve, ItemPartKey("platform")]
    public sealed class PlatformPart : DeckPart
    {
        public float thickness=.24f;
        public string finish, tint;
        public override void Write(JsonWriter writer)
        {
            base.Write(writer);
            writer.WritePropertyName("thickness"); writer.WriteValue(thickness);
            if(finish!=null){writer.WritePropertyName("finish");writer.WriteValue(finish);}
            if(tint!=null){writer.WritePropertyName("tint");writer.WriteValue(tint);}
        }
        public override void Read(JObject data)
        {
            thickness=(float)data["thickness"];
            finish=(string)data["finish"];tint=(string)data["tint"];
            data.Remove("thickness");data.Remove("finish");data.Remove("tint");
            base.Read(data);
        }
        public override void Validate(ItemNode item,BuildingDocument document)
        {
            base.Validate(item,document);
            if(!(thickness>=.08f && thickness<=1.5f))throw new InvalidOperationException("平台厚度超出范围");
        }

        public override bool Accepts(BuildingNode child) =>
            base.Accepts(child) || child is BezierStairNode ||
            child is ItemNode item && (item.Has<PlatformPart>() || !item.Has<DeckPart>());
    }

    [Preserve, ItemPartKey("window-outline")]
    public sealed class WindowOutlinePart : OutlinePart
    {
        protected override int Sides => 3;
    }

    [Preserve, ItemPartKey("bath")]
    public sealed class BathPart : OutlinePart { }

    [Preserve, ItemPartKey("pool")]
    public sealed class PoolPart : DeckPart, IShapeAssembly
    {
        public void EditShape(BuildingDocument document, ItemNode owner, Action edit) =>
            PoolAssembly.EditBasin(document, owner, edit);

        public float waterLevel = PoolAssembly.DefaultWaterLevel;
        public override bool Accepts(BuildingNode child) =>
            base.Accepts(child) || child is ItemNode item && item.Has<LadderPart>();
        public override void Write(JsonWriter writer)
        {
            base.Write(writer);
            writer.WritePropertyName("waterLevel");
            writer.WriteValue(waterLevel);
        }
        public override void Read(JObject data)
        {
            waterLevel = (float)data["waterLevel"];
            data.Remove("waterLevel");
            base.Read(data);
        }
        public override void Validate(ItemNode item, BuildingDocument document)
        {
            base.Validate(item,document);
            if (!(waterLevel >= PoolAssembly.Floor && waterLevel <= PoolAssembly.Rim))
                throw new InvalidOperationException("水位应在池底和池沿之间。");
        }
    }

    [Preserve, ItemPartKey("dry-volume")]
    public sealed class DryVolumePart : ItemPart
    {
        public float height = 2f;
        public override void Write(JsonWriter writer)
        {
            writer.WritePropertyName("height");
            writer.WriteValue(height);
        }
        public override void Read(JObject data)
        {
            Fields(data,"height");
            height = (float)data["height"];
        }
        public override void Validate(ItemNode item, BuildingDocument document)
        {
            if (!(height > 0) || float.IsInfinity(height)) throw new InvalidOperationException("Invalid dry volume.");
        }
    }

    [Preserve, ItemPartKey("ladder")]
    public class LadderPart : ItemPart
    {
        public Vector3 start, landing = new(0,2.4f,.9f);
        public override Type Family => typeof(LadderPart);
        protected virtual float MinRise => .25f;

        public override void Write(JsonWriter writer)
        {
            writer.WritePropertyName("start");
            SpecialNodeCodec.WriteVector(writer,start);
            writer.WritePropertyName("landing");
            SpecialNodeCodec.WriteVector(writer,landing);
        }

        public override void Read(JObject data)
        {
            Fields(data,"start","landing");
            start = SpecialNodeCodec.ReadVector(data["start"]);
            landing = SpecialNodeCodec.ReadVector(data["landing"]);
        }

        public override void Validate(ItemNode item, BuildingDocument document)
        {
            if (!(landing.y - start.y >= MinRise && start.sqrMagnitude < 10000 && landing.sqrMagnitude < 10000))
                throw new InvalidOperationException($"梯子落点必须高出起点 {MinRise} 米。");
        }
    }

    [Preserve, ItemPartKey("pool-ladder")]
    public sealed class PoolLadderPart : LadderPart
    {
        public PoolLadderPart() { start = PoolAssembly.LadderFoot; landing = Vector3.zero; }
        protected override float MinRise => .1f;
    }

}
