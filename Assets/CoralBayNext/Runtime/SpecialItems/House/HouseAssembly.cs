using System;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [Serializable] public sealed class HouseAssembly
    {
        public string houseDefinitionId;
        public HouseAssemblyPart[] parts;
        public HouseAssemblyStructure[] structure;
        public static HouseAssembly Read(HouseDefinition definition)
        {
            if(!definition||!definition.assembly)throw new InvalidOperationException("房屋未配置组合 JSON。");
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

