using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Edit = CoralBayNext.Model.Buildings.BuildingHistory.Edit;

namespace CoralBayNext.Model.Buildings
{
    public sealed class BuildingSession
    {
        readonly BuildingHistory history = new();
        // Injected by a live island. Decoding a document needs no scene or physics.
        public event Action<BuildingNode> ValidatePlacement;
        readonly Func<string,bool> exists;
        public bool CanUndo => history.CanUndo;
        public bool CanRedo => history.CanRedo;
        public int StateId {get;private set;}
        public int Revision {get;private set;}
        public bool IsUserCommit { get; private set; }
        public BuildingDocument Document{get;private set;}
        // Available only while notifying listeners of a full document commit.
        public BuildingDocument PreviousDocument { get; private set; }
        // Restricts automatic node updates during a scoped building edit.
        public string NodeUpdateScope { get; private set; }
        public void WithUpdateScope(string root, Action action)
        {
            var previous = NodeUpdateScope;
            NodeUpdateScope = root;
            try { action(); }
            finally { NodeUpdateScope = previous; }
        }
        public event Action Changed;
        // Update derived geometry before validation and the undo snapshot, in the same edit.
        public event Action<BuildingDocument> PreparingCommit;
        void NotifyChanged(bool userCommit = false)
        {
            var previous = IsUserCommit;
            IsUserCommit = userCommit;
            try { DispatchChanged(); }
            finally { IsUserCommit = previous; }
        }
        void DispatchChanged()
        {
            if (Changed == null) return;
            foreach (Action subscriber in Changed.GetInvocationList())
            {
                try { subscriber(); }
                catch (Exception error) { Debug.LogException(error); }
            }
        }
        BuildingDocument transaction;
        void EnsureEditable()
        {
            if (pendingAppend != null) throw new InvalidOperationException("A placement is awaiting save.");
        }

        public void Transaction(string label,Action operations)
        {
            EnsureEditable();
            if(transaction!=null){operations();return;}
            transaction=Document.Copy();
            try { operations(); var candidate = transaction; transaction = null; CommitCandidate(candidate); }
            finally{transaction=null;}
        }
        public void SetPose(string id,WorldPose pose)=>Execute("Transform",d=>d.SetWorld(id,pose));
        public BuildingSession(BuildingDocument doc,Func<string,bool> exists){this.exists=exists;doc.Validate(exists);Document=doc.Copy();Document.IndexCommitted();}
        public void Execute(string label,Action<BuildingDocument> change)
        {
            EnsureEditable();
            if(transaction!=null){change(transaction);return;}
            var candidate=Document.Copy();change(candidate);
            CommitCandidate(candidate);
        }
        void CommitCandidate(BuildingDocument candidate, bool automatic = false, Edit merge = null)
        {
            var scoped = NodeUpdateScope == null ? null : candidate.DescendantIds(new[] { NodeUpdateScope });
            foreach (var node in candidate.nodes)
                if (node != null && (scoped == null || scoped.Contains(node.id)))
                    SpecialNodeCodecs.Find(node.Type)?.AfterDocumentEdited(node, candidate);
            PreparingCommit?.Invoke(candidate);
            if (ValidatePlacement != null)
                foreach (var node in candidate.nodes) ValidatePlacement(node);
            candidate.ValidateAndIndex(exists);

            if (merge != null) merge.Merge(Document, Revision + 1);
            else history.Record(new Edit
            {
                snapshot = Document.Copy(), beforeState = StateId, afterState = Revision + 1
            });

            PreviousDocument = Document;
            Document = candidate;
            StateId = ++Revision;
            try { NotifyChanged(!automatic); }
            finally { PreviousDocument = null; }
        }

        public void ExecuteAutomatic(string label, Action<BuildingDocument> change, int originatingRevision)
        {
            EnsureEditable();
            if (transaction != null) { change(transaction); return; }
            var merge = originatingRevision == Revision ? history.Latest : null;
            var candidate = Document.Copy();
            change(candidate);
            CommitCandidate(candidate, automatic: true, merge: merge);
        }

        public IReadOnlyList<BuildingNode> ChangedAssembly {get; private set;}
        public void CreateAssembly(Action<BuildingSession> create)
        {
            var fragment = new BuildingSession(new BuildingDocument(),exists);
            create(fragment);
            EditAssembly(fragment.Document.nodes, true);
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
            if (insert && Document.nodes.Count + parts.Count > BuildingDocument.MaxNodes)
                throw new InvalidOperationException("Island capacity reached.");
            var snapshot = new BuildingNode[parts.Count];
            for (int i = 0; i < parts.Count; i++)
                snapshot[i] = (insert ? parts[i] : Document.Require(parts[i].id)).Copy();
            if (insert)
            {
                // The fragment must own its entire hierarchy.
                var candidate = new BuildingDocument();
                candidate.nodes.AddRange(snapshot);
                foreach (var node in parts)
                    if (!string.IsNullOrEmpty(node.parentId) && !ids.Contains(node.parentId))
                        throw new InvalidOperationException("Assembly must include its owning root.");
                candidate.Validate(exists);
                foreach (var node in snapshot) ValidatePlacement?.Invoke(node);
            }
            else
            {
                foreach (var id in ids)
                    if (Document.Children(id).Any(n=>!ids.Contains(n.id)) ||
                        Document.ReferencingNodes(id).Any(n=>!ids.Contains(n)))
                        throw new InvalidOperationException("Assembly has external dependants.");
            }
            var edit = new Edit { parts=snapshot, inserted=insert,
                beforeState=StateId,afterState=Revision+1 };
            history.Record(edit);
            ApplyAssembly(edit,insert,edit.afterState,true);
        }
        void ApplyAssembly(Edit edit,bool insert,int state,bool userCommit=false)
        {
            for (int i=0;i<edit.parts.Length;i++)
            {
                var node=edit.parts[i];
                if(insert) Document.InsertItem(node.Copy());
                else Document.RemoveItem(Document.Require(node.id));
            }
            Revision++; StateId=state;
            ChangedAssembly=edit.parts;
            try { NotifyChanged(userCommit); } finally { ChangedAssembly=null; }
        }
        public ItemNode ChangedItem { get; private set; }
        public bool CanEditLeaf => transaction == null && pendingAppend == null;
        public void EditLeaf(ItemNode item,bool insert)
        {
            if (!CanEditLeaf) throw new InvalidOperationException("Nested item edit.");
            if (insert)
            {
                Document.ValidateNewItem(item, exists);
                ValidatePlacement?.Invoke(item);
            }
            else
            {
                if (!Document.IsIndependentLeaf(item.id)) throw new InvalidOperationException("Item has dependants.");
                item = (ItemNode)Document.Require(item.id);
            }
            var edit = new Edit { item = (ItemNode)item.Copy(), inserted = insert,

                beforeState = StateId, afterState = Revision + 1 };
            history.Record(edit);
            ApplyLeaf(edit,insert,edit.afterState);
        }
        void ApplyLeaf(Edit edit,bool insert,int state)
        {
            if (insert) Document.InsertItem((ItemNode)edit.item.Copy());
            else Document.RemoveItem((ItemNode)Document.Require(edit.item.id));
            StateId=state; Revision++;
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
            ValidatePlacement?.Invoke(item);
            beforeAppend = StateId;
            pendingAppend = item;
            Document.InsertItem(item);
            StateId = ++Revision;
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
        }
        public void Load(BuildingDocument doc){doc.Validate(exists);Document=doc.Copy();Document.IndexCommitted();ClearHistory();Revision++;StateId=Revision;NotifyChanged();}
        public void Undo() { EnsureEditable(); Replay(history.Undo(), false); }
        public void Redo() { EnsureEditable(); Replay(history.Redo(), true); }

        void Replay(Edit edit, bool forward)
        {
            if (edit == null) return;
            int state = forward ? edit.afterState : edit.beforeState;
            bool insert = forward == edit.inserted;
            if (edit.parts != null) ApplyAssembly(edit, insert, state);
            else if (edit.item != null) ApplyLeaf(edit, insert, state);
            else
            {
                Document = edit.Swap(Document);
                Document.IndexCommitted();
                StateId = state;
                Revision++;
                NotifyChanged();
            }
        }
        public string Add(ItemNode item, string parent, Vector3 position)
        {
            item.id = Guid.NewGuid().ToString("N");
            item.parentId = parent ?? "";
            Execute("添加物品",document =>
            {
                document.nodes.Add(item);
                document.SetWorld(item.id,new WorldPose(position,0,1));
            });
            return item.id;
        }
        public string Group(string id)
        {string group=Guid.NewGuid().ToString("N");Execute("创建层级",d=>{var node=d.Require(id);d.nodes.Add(new GroupNode{id=group,parentId=node.parentId});d.Reparent(id,group);});return group;}
        public void Ungroup(string id)=>Execute("解散层级",d=>{var group=d.Require(id);if(group.GetType()!=typeof(GroupNode))throw new InvalidOperationException("只能解散普通层级。");foreach(var n in d.Children(id).ToArray())d.Reparent(n.id,group.parentId);d.nodes.Remove(group);});
        public void Delete(string id) => Execute("删除", d => d.RemoveSubtrees(new[] { id }));
        public static BuildingNode CopyWithIds(BuildingNode source, IReadOnlyDictionary<string,string> ids)
        {
            var copy = source.Copy();
            copy.id = ids[source.id];
            if (ids.TryGetValue(source.parentId ?? "",out var parent)) copy.parentId = parent;
            SpecialNodeCodecs.Find(copy.Type)?.RemapCopiedReferences(copy,ids);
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

