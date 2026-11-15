using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    public sealed class BuildingSession
    {
        sealed class Edit{public BuildingDocument before,after;}
        readonly List<Edit> history=new List<Edit>();readonly Func<string,bool> exists;int cursor;
        public BuildingDocument Document{get;private set;}
        public event Action Changed;
        BuildingDocument transaction;
        public void Transaction(string label,Action operations)
        {
            if(transaction!=null){operations();return;}
            transaction=Document.Copy();
            try{operations();var candidate=transaction;candidate.Validate(exists);transaction=null;
                Execute(label,d=>d.nodes=candidate.nodes.Select(n=>n.Copy()).ToList());}
            finally{transaction=null;}
        }
        public void SetPose(string id,WorldPose pose)=>Execute("Transform",d=>d.SetWorld(id,pose));
        public BuildingSession(BuildingDocument doc,Func<string,bool> exists){this.exists=exists;doc.Validate(exists);Document=doc.Copy();}
        public void Execute(string label,Action<BuildingDocument> change)
        {
            if(transaction!=null){change(transaction);return;}
            var candidate=Document.Copy();change(candidate);candidate.Validate(exists);
            history.RemoveRange(cursor,history.Count-cursor);history.Add(new Edit{before=Document.Copy(),after=candidate.Copy()});if(history.Count>80)history.RemoveAt(0);cursor=history.Count;Document=candidate;Changed?.Invoke();
        }
        public void Load(BuildingDocument doc){doc.Validate(exists);Document=doc.Copy();history.Clear();cursor=0;Changed?.Invoke();}
        public void Undo(){if(cursor>0){Document=history[--cursor].before.Copy();Changed?.Invoke();}}
        public void Redo(){if(cursor<history.Count){Document=history[cursor++].after.Copy();Changed?.Invoke();}}
        public string Add(string itemId,string name,string parent,Vector3 position)
        {string id=Guid.NewGuid().ToString("N");Execute("添加物品",d=>{d.nodes.Add(new ItemNode{id=id,parentId=parent??"",name=name,itemId=itemId});d.SetWorld(id,new WorldPose(position,0,1));});return id;}
        public string Group(string id)
        {string group=Guid.NewGuid().ToString("N");Execute("创建层级",d=>{var node=d.Require(id);d.nodes.Add(new GroupNode{id=group,parentId=node.parentId,name="普通层级"});d.Reparent(id,group);});return group;}
        public void Ungroup(string id)=>Execute("解散层级",d=>{var group=d.Require(id);if(!(group is GroupNode))throw new InvalidOperationException("只能解散普通层级。");foreach(var n in d.Children(id).ToArray())d.Reparent(n.id,group.parentId);d.nodes.Remove(group);});
        public void Delete(string id)=>Execute("删除",d=>{var removed=new HashSet<string>{id};bool changed;do{changed=false;foreach(var n in d.nodes)if((removed.Contains(n.parentId??""))&&removed.Add(n.id))changed=true;}while(changed);d.nodes.RemoveAll(n=>removed.Contains(n.id));});
        public string Duplicate(string id)
        {
            string result=null;Execute("复制",d=>{var ids=new HashSet<string>{id};bool changed;do{changed=false;foreach(var n in d.nodes)if(ids.Contains(n.parentId??"")&&ids.Add(n.id))changed=true;}while(changed);
                var source=d.nodes.Where(n=>ids.Contains(n.id)).ToArray();var map=source.ToDictionary(n=>n.id,n=>Guid.NewGuid().ToString("N"));foreach(var n in source){var copy=n.Copy();copy.id=map[n.id];if(map.TryGetValue(n.parentId??"",out var parent))copy.parentId=parent;if(copy is BoardwalkNode boardwalk)foreach(var point in boardwalk.points)if(point.target!=null&&map.TryGetValue(point.target.targetId,out var targetId))point.target.targetId=targetId;d.nodes.Add(copy);}result=map[id];var offset=new Vector3(2,0,2);if(d.Require(result) is GroupNode||d.Require(result) is HouseNode){foreach(var item in d.ItemsIn(result))item.transform.position+=offset;}else{var pose=d.World(result);d.SetWorld(result,new WorldPose(pose.Position+offset,pose.Yaw,pose.Scale));}});return result;
        }
    }
}
