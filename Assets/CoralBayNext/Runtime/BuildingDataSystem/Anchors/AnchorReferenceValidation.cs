using System;
using System.Collections.Generic;
using System.Linq;
namespace CoralBayNext.Model.Buildings
{
    public static class AnchorReferenceValidation
    {
        public static void Validate(BuildingDocument doc)
        {
            var invalid=InvalidPaths(doc);
            if(invalid.Count!=0)throw new InvalidOperationException("路径锚点无效或循环引用："+invalid.First());
        }

        // Remove only paths with an invalid knot, or knots depending on a cycle.
        internal static HashSet<string> InvalidPaths(BuildingDocument doc)
        {
            var invalid=new HashSet<string>();
            var counts=new Dictionary<(string,string),int>();
            var dependents=new Dictionary<(string,string),List<(string,string)>>();
            foreach(var node in doc.nodes.OfType<BoardwalkNode>())
            foreach(var p in node.points)
            {
                var key=(node.id,p.id);
                counts[key]=0;
                void DependsOn(string path,string point)
                {
                    counts[key]++;
                    if(!dependents.TryGetValue((path,point),out var list))dependents[(path,point)]=list=new();
                    list.Add(key);
                }
                var target=p.target;
                if(target==null)continue;
                try
                {
                if(target.anchor==HouseBlockNode.BalconyCorner)
                {
                    if(!node.IsRailing || doc.Find(target.targetId) is not HouseBlockNode {definitionId:"house-block-balcony"} ||
                        !int.TryParse(target.pointId,out int corner) || corner<0 || corner>3)throw new InvalidOperationException("阳台栏杆的角点无效。");
                    continue;
                }
                if(target.anchor=="socket"){if(!(doc.Find(target.targetId) is SpatialNode)||string.IsNullOrWhiteSpace(target.pointId))throw new InvalidOperationException("目标锚点无效。");continue;}
                if(!(doc.Find(target.targetId) is BoardwalkNode other))throw new InvalidOperationException("点引用的目标不存在或尚不支持该目标类型。");
                int start=other.points.FindIndex(q=>q.id==target.pointId);if(start<0)throw new InvalidOperationException("引用的控制点不存在。");
                if(target.anchor=="point")DependsOn(other.id,target.pointId);
                else if(target.anchor=="edge")
                {
                    int end=other.points.FindIndex(q=>q.id==target.endPointId);if(end!=start+1||float.IsNaN(target.t)||target.t<0||target.t>1||(target.side!=-1&&target.side!=1))throw new InvalidOperationException("边缘锚点无效。");
                    for(int i=Math.Max(0,start-1);i<=Math.Min(other.points.Count-1,end+1);i++)DependsOn(other.id,other.points[i].id);
                }
                else throw new InvalidOperationException("未知锚点类型："+target.anchor);
                }
                catch(InvalidOperationException){invalid.Add(node.id);}
            }
            var ready=new Queue<(string,string)>(counts.Where(p=>p.Value==0).Select(p=>p.Key));
            while(ready.Count>0)
            {
                var key=ready.Dequeue();
                if(!dependents.TryGetValue(key,out var list))continue;
                foreach(var dependent in list)if(--counts[dependent]==0)ready.Enqueue(dependent);
            }
            foreach(var p in counts)if(p.Value!=0)invalid.Add(p.Key.Item1);
            return invalid;
        }
    }
}