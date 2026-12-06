using System;
using System.Collections.Generic;
using System.Linq;
namespace CoralBayNext.Presentation
{
    [Serializable] public sealed class ConstructionPart
    {
        public string nodeId,definitionId;
        public long price;
        public ConstructionPart Copy()=>new ConstructionPart{nodeId=nodeId,definitionId=definitionId,price=price};
    }
    [Serializable] public sealed class ConstructionEntry
    {
        public string islandId,nodeId,definitionId;
        public long price;
        public bool pending;
        public List<ConstructionPart> parts=new List<ConstructionPart>();
        public ConstructionEntry Copy()=>new ConstructionEntry{islandId=islandId,nodeId=nodeId,definitionId=definitionId,price=price,pending=pending,parts=parts?.Select(p=>p.Copy()).ToList()};
    }
}
