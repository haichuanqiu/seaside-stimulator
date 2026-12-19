using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace CoralBayNext.Model.Buildings
{
    public sealed partial class BuildingDocument
    {
        public IEnumerable<ItemNode> PlatformDescendants(string id)
        {
            foreach (var node in Children(id))
            {
                if (node is not ItemNode platform || !platform.Has<PlatformPart>()) continue;
                yield return platform;
                foreach (var descendant in PlatformDescendants(platform.id)) yield return descendant;
            }
        }

        public IEnumerable<ItemNode> PlatformChain(string id)
        {
            for (var node=Find(id); node is ItemNode platform && platform.Has<PlatformPart>(); node=Find(platform.parentId))
                yield return platform;
        }
    }
}
