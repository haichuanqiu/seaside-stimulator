using System;
using System.IO;
using System.Linq;
using CoralBayNext.Simulation;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class IslandMetadataStore
    {
        readonly string path, island;
        string persisted;

        public IslandMetadataStore(string root, string islandId)
        {
            if (string.IsNullOrEmpty(islandId) || !islandId.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_'))
                throw new ArgumentException(nameof(islandId));
            island = islandId;
            path = Path.Combine(root, "IslandMetadata", island + ".json");
        }

        public IslandMetadata Read()
        {
            if (!File.Exists(path)) return new IslandMetadata { islandId = island };
            persisted = File.ReadAllText(path);
            var data = JsonUtility.FromJson<IslandMetadata>(persisted);
            if (data == null || data.islandId != island || data.dockOrder == null)
                throw new InvalidDataException("岛屿信息与当前岛屿不匹配。");
            return data;
        }

        public void Save(IslandMetadata data)
        {
            if (data.islandId != island) throw new InvalidOperationException("不能写入其他岛屿的信息。");
            var json = JsonUtility.ToJson(data, true);
            if (json == persisted) return;
            IslandSaveSlot.WriteAtomic(path, json);
            persisted = json;
        }
    }
}
