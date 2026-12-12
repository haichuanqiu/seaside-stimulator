using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CoralBayNext.Model.Buildings
{
    public sealed class BuildingSession
    {
        sealed class Edit{public BuildingNode[] parts; public ItemNode item;public bool inserted;public BuildingDocument before,after;public int beforeState,afterState;}
        readonly List<Edit> history=new List<Edit>();readonly Func<string,bool> exists;int cursor;
        public bool CanUndo => cursor > 0;
        public bool CanRedo => cursor < history.Count;
        public int StateId {get;private set;}
        public int Revision {get;private set;}
        public int LastEditFrame {get;private set;}=-1;
        public BuildingDocument Document{get;private set;}
        // Available only while notifying listeners of a full document commit.
        public BuildingDocument PreviousDocument { get; private set; }
        // Restricts automatic node updates during a scoped building edit.
        public string NodeUpdateScope { get; set; }
        public event Action Changed;
        // Update derived geometry before validation and the undo snapshot, in the same edit.
        public event Action<BuildingDocument> PreparingCommit;
        void NotifyChanged()
        {
            if (Changed == null) return;
            foreach (Action subscriber in Changed.GetInvocationList())
            {
                try { subscriber(); }
                catch (Exception error) { Debug.LogException(error); }
            }
        }
        BuildingDocument transaction;
        public void Transaction(string label,Action operations)
        {
            if(transaction!=null){operations();return;}
            transaction=Document.Copy();
            try { operations(); var candidate = transaction; transaction = null; CommitCandidate(candidate); }
            finally{transaction=null;}
        }
        public void SetPose(string id,WorldPose pose)=>Execute("Transform",d=>d.SetWorld(id,pose));
        public BuildingSession(BuildingDocument doc,Func<string,bool> exists){this.exists=exists;doc.Validate(exists);Document=doc.Copy();Document.IndexCommitted();}
        public void Execute(string label,Action<BuildingDocument> change)
        {
            if(transaction!=null){change(transaction);return;}
            var candidate=Document.Copy();change(candidate);
            CommitCandidate(candidate);
        }
        void UpdateEditedNodes(BuildingDocument candidate)
        {
            HashSet<string> scoped=null;
            if(NodeUpdateScope!=null)
            {
                var children=new Dictionary<string,List<BuildingNode>>();
                foreach(var node in candidate.nodes)
                {
                    if(node==null)continue;
                    var parent=node.parentId??"";
                    if(!children.TryGetValue(parent,out var list))children[parent]=list=new List<BuildingNode>();
                    list.Add(node);
                }
                scoped=new HashSet<string>();var pending=new Stack<string>();pending.Push(NodeUpdateScope);
                while(pending.Count>0)
                {
                    var id=pending.Pop();
                    if(!scoped.Add(id)||!children.TryGetValue(id,out var list))continue;
                    foreach(var child in list)if(!string.IsNullOrEmpty(child.id))pending.Push(child.id);
                }
            }
            foreach(var node in candidate.nodes)
                if(node!=null && (scoped==null || scoped.Contains(node.id)))
                    SpecialNodeCodecs.Find(node.Type)?.AfterDocumentEdited(node,candidate);
        }
        void CommitCandidate(BuildingDocument candidate)
        {
            UpdateEditedNodes(candidate);
            PreparingCommit?.Invoke(candidate);
            candidate.Validate(exists);
            history.RemoveRange(cursor,history.Count-cursor);history.Add(new Edit{before=Document.Copy(),after=candidate.Copy(),beforeState=StateId,afterState=Revision+1});if(history.Count>80)history.RemoveAt(0);cursor=history.Count;PreviousDocument=Document;Document=candidate;Document.IndexCommitted();Revision++;StateId=Revision;LastEditFrame=Time.frameCount;try{NotifyChanged();}finally{PreviousDocument=null;}
        }
        public void ExecuteAutomatic(string label,Action<BuildingDocument> change,int originatingRevision)
        {
            if(originatingRevision<0||originatingRevision!=Revision||cursor==0||cursor!=history.Count){Execute(label,change);LastEditFrame=-1;return;}
            var candidate=Document.Copy();change(candidate);
            UpdateEditedNodes(candidate);
            PreparingCommit?.Invoke(candidate);
            candidate.Validate(exists);
            var edit = history[cursor-1];
            if (edit.parts != null)
            {
                var before=Document.Copy();
                if(edit.inserted)
                {
                    var ids=new HashSet<string>(edit.parts.Select(n=>n.id));
                    before.nodes.RemoveAll(n=>ids.Contains(n.id));
                }
                else for(int i=0;i<edit.parts.Length;i++) before.nodes.Add(edit.parts[i].Copy());
                edit.before=before; edit.parts=null;
            }
            if (edit.item != null)
            {
                var before = Document.Copy();
                if (edit.inserted) before.nodes.RemoveAll(node => node.id == edit.item.id);
                else before.nodes.Add(edit.item.Copy());
                edit.before = before;
                edit.item = null;
            }
            history[cursor-1].after=candidate.Copy();history[cursor-1].afterState=Revision+1;PreviousDocument=Document;Document=candidate;Document.IndexCommitted();Revision++;StateId=Revision;LastEditFrame=-1;try{NotifyChanged();}finally{PreviousDocument=null;}
        }
        public IReadOnlyList<BuildingNode> ChangedAssembly {get; private set;}
        public void CreateAssembly(Action<BuildingSession> create)
        {
            var fragment = new BuildingSession(new BuildingDocument(),exists);
            create(fragment);
            var parts = fragment.Document.nodes;
            if (Document.nodes.Count + parts.Count > 2000 || parts.Any(n=>Document.Find(n.id)!=null))
                throw new InvalidOperationException("Invalid assembly size or duplicate node ID.");
            EditAssembly(parts,true);
        }
        public void EditAssembly(IReadOnlyList<BuildingNode> parts,bool insert)
        {
            if (!CanEditLeaf) throw new InvalidOperationException("Another edit is in progress.");
            if (parts == null) throw new ArgumentNullException(nameof(parts));
            if (parts.Count == 0) return;
            var ids = new HashSet<string>();
            foreach (var node in parts)
            {
                if (node == null || string.IsNullOrWhiteSpace(node.id) || !ids.Add(node.id))
                    throw new InvalidOperationException("Invalid or duplicate assembly node.");
                if (insert == (Document.Find(node.id) != null))
                    throw new InvalidOperationException("Assembly node existence mismatch.");
            }
            if (insert)
            {
                // Validate the proposed fragment with its ancestors before touching live storage.
                var candidate = new BuildingDocument();
                foreach (var node in parts) candidate.nodes.Add(node.Copy());
                foreach (var node in parts)
                    if (!string.IsNullOrEmpty(node.parentId) && !ids.Contains(node.parentId))
                        throw new InvalidOperationException("Assembly must include its owning root.");
                candidate.Validate(exists);
                if (Document.nodes.Count + parts.Count > 2000)
                    throw new InvalidOperationException("Island capacity reached.");
            }
            else
            {
                foreach (var id in ids)
                    if (Document.Children(id).Any(n=>!ids.Contains(n.id)) ||
                        Document.ReferencingNodes(id).Any(n=>!ids.Contains(n)))
                        throw new InvalidOperationException("Assembly has external dependants.");
            }
            var edit = new Edit { parts=parts.Select(n=>n.Copy()).ToArray(), inserted=insert,
                beforeState=StateId,afterState=Revision+1 };
            history.RemoveRange(cursor,history.Count-cursor);
            history.Add(edit);
            if (history.Count>80) history.RemoveAt(0);
            cursor=history.Count;
            ApplyAssembly(edit,insert,edit.afterState);
        }
        void ApplyAssembly(Edit edit,bool insert,int state)
        {
            for (int i=0;i<edit.parts.Length;i++)
            {
                var node=edit.parts[i];
                if(insert) Document.InsertItem(node.Copy());
                else Document.RemoveItem(Document.Require(node.id));
            }
            Revision++; StateId=state; LastEditFrame=Time.frameCount;
            ChangedAssembly=edit.parts;
            try { NotifyChanged(); } finally { ChangedAssembly=null; }
        }
        public ItemNode ChangedItem { get; private set; }
        public bool CanEditLeaf => transaction == null && pendingAppend == null;
        public void EditLeaf(ItemNode item,bool insert)
        {
            if (!CanEditLeaf) throw new InvalidOperationException("Nested item edit.");
            if (insert) Document.ValidateNewItem(item, exists);
            else if (!Document.IsIndependentLeaf(item.id)) throw new InvalidOperationException("Item has dependants.");
            var edit = new Edit { item = (ItemNode)item.Copy(), inserted = insert,
                
                beforeState = StateId, afterState = Revision + 1 };
            history.RemoveRange(cursor,history.Count-cursor);
            history.Add(edit);
            if (history.Count > 80) history.RemoveAt(0);
            cursor = history.Count;
            ApplyLeaf(edit,insert,edit.afterState);
        }
        void ApplyLeaf(Edit edit,bool insert,int state)
        {
            if (insert) Document.InsertItem((ItemNode)edit.item.Copy());
            else Document.RemoveItem((ItemNode)Document.Require(edit.item.id));
            StateId=state; Revision++; LastEditFrame=-1;
            ChangedItem=edit.item;
            try { NotifyChanged(); } finally { ChangedItem=null; }
        }
        ItemNode pendingAppend;
        int beforeAppend;
        public string PendingAppendId => pendingAppend?.id;

        // Walk placement saves immediately. Keep just the inserted node until save accepts it.
        public void AppendForSave(ItemNode item)
        {
            if (transaction != null || pendingAppend != null)
                throw new InvalidOperationException("Another placement is in progress.");
            Document.ValidateNewItem(item, exists);
            beforeAppend = StateId;
            pendingAppend = item;
            Document.InsertItem(item);
            StateId = ++Revision;
            LastEditFrame = -1;
            NotifyChanged();
        }

        public bool RollbackAppend()
        {
            if (pendingAppend == null) return false;
            Document.RemoveItem(pendingAppend);
            pendingAppend = null;
            StateId = beforeAppend;
            Revision++;
            NotifyChanged();
            return true;
        }

        public void ClearHistory()
        {
            pendingAppend = null;
            history.Clear();
            cursor=0;
            LastEditFrame=-1;
        }
        public void Load(BuildingDocument doc){doc.Validate(exists);Document=doc.Copy();Document.IndexCommitted();ClearHistory();Revision++;StateId=Revision;NotifyChanged();}
        public void Undo(){if(cursor>0){var entry=history[--cursor];if(entry.parts!=null){ApplyAssembly(entry,!entry.inserted,entry.beforeState);return;}if(entry.item!=null){ApplyLeaf(entry,!entry.inserted,entry.beforeState);return;}Document=entry.before.Copy();Document.IndexCommitted();StateId=history[cursor].beforeState;Revision++;LastEditFrame=-1;NotifyChanged();}}
        public void Redo(){if(cursor<history.Count){var entry=history[cursor];if(entry.parts!=null){cursor++;ApplyAssembly(entry,entry.inserted,entry.afterState);return;}if(entry.item!=null){cursor++;ApplyLeaf(entry,entry.inserted,entry.afterState);return;}Document=entry.after.Copy();Document.IndexCommitted();StateId=history[cursor++].afterState;Revision++;LastEditFrame=-1;NotifyChanged();}}
        public string Add(string itemId,string parent,Vector3 position)
        {string id=Guid.NewGuid().ToString("N");Execute("添加物品",d=>{d.nodes.Add(new ItemNode{id=id,parentId=parent??"",itemId=itemId});d.SetWorld(id,new WorldPose(position,0,1));});return id;}
        public string Group(string id)
        {string group=Guid.NewGuid().ToString("N");Execute("创建层级",d=>{var node=d.Require(id);d.nodes.Add(new GroupNode{id=group,parentId=node.parentId});d.Reparent(id,group);});return group;}
        public void Ungroup(string id)=>Execute("解散层级",d=>{var group=d.Require(id);if(group.GetType()!=typeof(GroupNode))throw new InvalidOperationException("只能解散普通层级。");foreach(var n in d.Children(id).ToArray())d.Reparent(n.id,group.parentId);d.nodes.Remove(group);});
        public void Delete(string id)=>Execute("删除",d=>{var removed=new HashSet<string>{id};bool changed;do{changed=false;foreach(var n in d.nodes)if((removed.Contains(n.parentId??""))&&removed.Add(n.id))changed=true;}while(changed);d.RemoveNodes(removed);});
        public static BuildingNode CopyWithIds(BuildingNode source, IReadOnlyDictionary<string,string> ids)
        {
            var copy = source.Copy();
            copy.id = ids[source.id];
            if (ids.TryGetValue(source.parentId ?? "",out var parent)) copy.parentId = parent;
            SpecialNodeCodecs.Find(copy.Type)?.RemapCopiedReferences(copy,ids);
            if (copy is ItemNode { curtainWindowId: {} windowId } curtain)
            {
                if (ids.TryGetValue(windowId,out var replacement)) curtain.curtainWindowId = replacement;
                else curtain.ReleaseCurtain();
            }
            if (copy is ItemNode item && item.landing is {} link)
                item.landing = ids.TryGetValue(link.hostId,out var host) ? new PassageLandingLink(host,link.key) : null;
            if (copy is ItemNode { hammockEnds: {} ends })
                for (int i=0;i<ends.Length;i++)
                    if (ids.TryGetValue(ends[i].nodeId ?? "",out var support)) ends[i].nodeId = support;
            if (copy is BoardwalkNode path)
            {
                if (path.curve is OffsetBezierPath fitted && fitted.edgeHostId != null)
                {
                    fitted.fittedToEdge = ids.TryGetValue(fitted.edgeHostId,out var deck);
                    fitted.edgeHostId = deck;
                }
                foreach (var point in path.points)
                    if (point.target != null && ids.TryGetValue(point.target.targetId,out var target))
                        point.target.targetId = target;
            }
            return copy;
        }

        public string Duplicate(string id)
        {
            string result=null;Execute("复制",d=>{
                var source = d.SubtreeIds(id);
                var map = source.ToDictionary(key=>key,key=>Guid.NewGuid().ToString("N"));
                foreach (var node in d.nodes.Where(n=>source.Contains(n.id)).ToArray())
                    d.nodes.Add(CopyWithIds(node,map));
                result=map[id];var offset=new Vector3(2,0,2);if(d.Require(result) is GroupNode||(SpecialNodeCodecs.Find(d.Require(result).Type)?.MoveDescendantsWhenDuplicated(d.Require(result))??false)){foreach(var item in d.ItemsIn(result))item.transform.position+=offset;}else{var pose=d.World(result);d.SetWorld(result,new WorldPose(pose.Position+offset,pose.Yaw,pose.Scale));}});return result;
        }
    }
}

