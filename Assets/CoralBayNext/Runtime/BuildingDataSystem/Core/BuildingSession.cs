using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    public sealed class BuildingSession
    {
        sealed class Edit{public BuildingDocument before,after;public int beforeState,afterState;}
        readonly List<Edit> history=new List<Edit>();readonly Func<string,bool> exists;int cursor;
        public bool CanUndo => cursor > 0;
        public bool CanRedo => cursor < history.Count;
        public int StateId {get;private set;}
        public int Revision {get;private set;}
        public int LastEditFrame {get;private set;}=-1;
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
            var candidate=Document.Copy();change(candidate);
            foreach(var node in candidate.nodes)SpecialNodeCodecs.Find(node.Type)?.AfterDocumentEdited(node,candidate);
            candidate.Validate(exists);
            history.RemoveRange(cursor,history.Count-cursor);history.Add(new Edit{before=Document.Copy(),after=candidate.Copy(),beforeState=StateId,afterState=Revision+1});if(history.Count>80)history.RemoveAt(0);cursor=history.Count;Document=candidate;Revision++;StateId=Revision;LastEditFrame=Time.frameCount;Changed?.Invoke();
        }
        public void ExecuteAutomatic(string label,Action<BuildingDocument> change,int originatingRevision)
        {
            if(originatingRevision<0||originatingRevision!=Revision||cursor==0||cursor!=history.Count){Execute(label,change);LastEditFrame=-1;return;}
            var candidate=Document.Copy();change(candidate);
            foreach(var node in candidate.nodes)SpecialNodeCodecs.Find(node.Type)?.AfterDocumentEdited(node,candidate);
            candidate.Validate(exists);history[cursor-1].after=candidate.Copy();history[cursor-1].afterState=Revision+1;Document=candidate;Revision++;StateId=Revision;LastEditFrame=-1;Changed?.Invoke();
        }
        public void ClearHistory()
        {
            history.Clear();
            cursor=0;
            LastEditFrame=-1;
        }
        public void Load(BuildingDocument doc){doc.Validate(exists);Document=doc.Copy();ClearHistory();Revision++;StateId=Revision;Changed?.Invoke();}
        public void Undo(){if(cursor>0){Document=history[--cursor].before.Copy();StateId=history[cursor].beforeState;Revision++;LastEditFrame=-1;Changed?.Invoke();}}
        public void Redo(){if(cursor<history.Count){Document=history[cursor].after.Copy();StateId=history[cursor++].afterState;Revision++;LastEditFrame=-1;Changed?.Invoke();}}
        public string Add(string itemId,string name,string parent,Vector3 position)
        {string id=Guid.NewGuid().ToString("N");Execute("添加物品",d=>{d.nodes.Add(new ItemNode{id=id,parentId=parent??"",name=name,itemId=itemId});d.SetWorld(id,new WorldPose(position,0,1));});return id;}
        public string Group(string id)
        {string group=Guid.NewGuid().ToString("N");Execute("创建层级",d=>{var node=d.Require(id);d.nodes.Add(new GroupNode{id=group,parentId=node.parentId,name="普通层级"});d.Reparent(id,group);});return group;}
        public void Ungroup(string id)=>Execute("解散层级",d=>{var group=d.Require(id);if(!(group is GroupNode))throw new InvalidOperationException("只能解散普通层级。");foreach(var n in d.Children(id).ToArray())d.Reparent(n.id,group.parentId);d.nodes.Remove(group);});
        public void Delete(string id)=>Execute("删除",d=>{var removed=new HashSet<string>{id};bool changed;do{changed=false;foreach(var n in d.nodes)if((removed.Contains(n.parentId??""))&&removed.Add(n.id))changed=true;}while(changed);d.nodes.RemoveAll(n=>removed.Contains(n.id));});
        public string Duplicate(string id)
        {
            string result=null;Execute("复制",d=>{var ids=new HashSet<string>{id};bool changed;do{changed=false;foreach(var n in d.nodes)if(ids.Contains(n.parentId??"")&&ids.Add(n.id))changed=true;}while(changed);
                var source=d.nodes.Where(n=>ids.Contains(n.id)).ToArray();var map=source.ToDictionary(n=>n.id,n=>Guid.NewGuid().ToString("N"));foreach(var n in source){var copy=n.Copy();copy.id=map[n.id];if(map.TryGetValue(n.parentId??"",out var parent))copy.parentId=parent;SpecialNodeCodecs.Find(copy.Type)?.RemapCopiedReferences(copy,map);
                    if (copy is ItemNode bed && bed.hammockEnds != null)
                    {
                        for (int end = 0; end < bed.hammockEnds.Length; end++)
                            if (map.TryGetValue(bed.hammockEnds[end].nodeId ?? "", out var newSupport))
                                bed.hammockEnds[end].nodeId = newSupport;
                    }
                    if(copy is BoardwalkNode boardwalk)foreach(var point in boardwalk.points)if(point.target!=null&&map.TryGetValue(point.target.targetId,out var targetId))point.target.targetId=targetId;d.nodes.Add(copy);}result=map[id];var offset=new Vector3(2,0,2);if(d.Require(result) is GroupNode||(SpecialNodeCodecs.Find(d.Require(result).Type)?.MoveDescendantsWhenDuplicated(d.Require(result))??false)){foreach(var item in d.ItemsIn(result))item.transform.position+=offset;}else{var pose=d.World(result);d.SetWorld(result,new WorldPose(pose.Position+offset,pose.Yaw,pose.Scale));}});return result;
        }
    }
}
