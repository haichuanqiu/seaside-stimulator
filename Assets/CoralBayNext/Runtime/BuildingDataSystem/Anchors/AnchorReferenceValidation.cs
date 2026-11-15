using System;
using System.Collections.Generic;
using System.Linq;
namespace CoralBayNext.Model.Buildings
{
    public static class AnchorReferenceValidation
    {
        public static void Validate(BuildingDocument doc)
        {
            var edges=new Dictionary<string,List<string>>();
            foreach(var node in doc.nodes.OfType<BoardwalkNode>())foreach(var p in node.points)
            {
                var key=node.id+":"+p.id;var deps=new List<string>();edges[key]=deps;var target=p.target;if(target==null)continue;
                if(target.anchor=="socket"){if(!(doc.Find(target.targetId) is SpatialNode)||string.IsNullOrWhiteSpace(target.pointId))throw new InvalidOperationException("目标锚点无效。");continue;}
                if(!(doc.Find(target.targetId) is BoardwalkNode other))throw new InvalidOperationException("点引用的目标不存在或尚不支持该目标类型。");
                int start=other.points.FindIndex(q=>q.id==target.pointId);if(start<0)throw new InvalidOperationException("引用的控制点不存在。");
                if(target.anchor=="point")deps.Add(other.id+":"+target.pointId);
                else if(target.anchor=="edge")
                {
                    int end=other.points.FindIndex(q=>q.id==target.endPointId);if(end!=start+1||float.IsNaN(target.t)||target.t<0||target.t>1||(target.side!=-1&&target.side!=1))throw new InvalidOperationException("边缘锚点无效。");
                    for(int i=Math.Max(0,start-1);i<=Math.Min(other.points.Count-1,end+1);i++)deps.Add(other.id+":"+other.points[i].id);
                }
                else throw new InvalidOperationException("未知锚点类型："+target.anchor);
            }
            var done=new HashSet<string>();var active=new HashSet<string>();
            void Visit(string key){if(done.Contains(key))return;if(!active.Add(key))throw new InvalidOperationException("点引用不能形成循环。");foreach(var dependency in edges[key])Visit(dependency);active.Remove(key);done.Add(key);}
            foreach(var key in edges.Keys)Visit(key);
        }
    }
}
