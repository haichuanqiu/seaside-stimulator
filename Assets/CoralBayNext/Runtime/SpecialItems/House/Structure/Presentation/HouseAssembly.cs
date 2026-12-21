using System;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [Serializable] public sealed class HouseAssembly
    {
        public string houseDefinitionId;
        public HouseAssemblyPart[] parts;
        public HouseAssemblyStructure[] structure;
        BuildingDocument layout;
        string rootId, entranceId;
        public bool HasLayout => layout != null;

        // The layout uses house-local coordinates. Remap IDs before moving the whole
        // hierarchy so attached lamps always resolve to this instance's roof.
        public string PlaceLayout(BuildingDocument document, string parentId, WorldPose pose, out string entrance)
        {
            var ids = layout.nodes.ToDictionary(n=>n.id, n=>Guid.NewGuid().ToString("N"));
            foreach (var source in layout.nodes)
            {
                var node = BuildingSession.CopyWithIds(source, ids);
                if (source.id == rootId) node.parentId = parentId;
                document.nodes.Add(node);
            }
            string house = ids[rootId];
            document.SetWorld(house,pose);
            entrance = ids[entranceId];
            return house;
        }

        public static HouseAssembly Read(HouseDefinition definition, BuildingWorldData world=null)
        {
            if(!definition||!definition.assembly)throw new InvalidOperationException("房屋未配置组合 JSON。");
            if (!string.IsNullOrEmpty(definition.layoutEntranceId))
            {
                var doc = new BuildingStore(null, key=>world?.DefinitionExists(key) ?? !string.IsNullOrEmpty(key)).Decode(definition.assembly.text);
                var root = doc.nodes.OfType<HouseNode>().Single();
                var entry = (ItemNode)doc.Require(definition.layoutEntranceId);
                if (root.definitionId != definition.id || root.transform.position != Vector3.zero ||
                    root.transform.yaw != 0 || root.transform.scale != 1 ||
                    doc.SubtreeIds(root.id).Count != doc.nodes.Count)
                    throw new InvalidOperationException("房屋预设必须是以原点为中心的单栋建筑。");
                return new HouseAssembly {
                    houseDefinitionId=definition.id, layout=doc, rootId=root.id, entranceId=entry.id,
                    structure=Array.Empty<HouseAssemblyStructure>(),
                    parts=new[]{new HouseAssemblyPart {
                        itemId=entry.itemId, floorIndex=HouseFloorNode.OutdoorIndex,
                        position=entry.transform.position, yaw=entry.transform.yaw,
                        scale=entry.transform.scale, entranceAnchorId="entrance"
                    }}
                };
            }
            var result=JsonUtility.FromJson<HouseAssembly>(definition.assembly.text);
            if(result==null||result.houseDefinitionId!=definition.id||result.parts==null||result.structure==null)throw new InvalidOperationException("房屋组合 JSON 无效。");
            return result;
        }
    }
    [Serializable] public sealed class HouseAssemblyStructure
    {
        public string definitionId;
        public Vector3 position;
        public float yaw, scale=1;
    }
    [Serializable] public sealed class HouseAssemblyPart
    {
        public string itemId;
        public int floorIndex;
        public Vector3 position;
        public float yaw;
        public float scale=1;
        public string entranceAnchorId;
    }
}

