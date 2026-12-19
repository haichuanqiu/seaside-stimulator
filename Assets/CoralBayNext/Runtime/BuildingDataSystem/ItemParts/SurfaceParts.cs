using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{

    public abstract class SurfacePart : ItemPart
    {
        public override void Read(JObject data) => Fields(data);
        public override void Write(JsonWriter writer) { }
    }

    [Preserve, ItemPartKey("footprint")]
    public sealed class FootprintPart : SurfacePart, IFootprintHandles { }

    [Preserve, ItemPartKey("child-surface")]
    public sealed class ChildSurfacePart : SurfacePart, IChildSurface { }

}
