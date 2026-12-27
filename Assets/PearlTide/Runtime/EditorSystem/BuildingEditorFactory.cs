using System.Collections.Generic;
using PearlTide.Model.Buildings;

namespace PearlTide.Presentation
{
    public interface INodeViewFactory
    {
        string NodeKind { get; }
        void CreateView(BuildingNode node, UnityEngine.GameObject root);
    }

    public interface ISelectionEditor : INodeViewFactory
    {
        string ContainerKind { get; }
        bool IsEditing { get; }
        bool CapturesDrag(UnityEngine.Vector2 pixel);
        void UpdateUI(BuildingNode selected, BuildingNode context);
        void ReleaseUI();
        void RefreshContext(BuildingNode selected, BuildingNode context);
        void RefreshSelection(BuildingNode selected);
        void RefreshActions(BuildingNode selected);
    }

    // A registration owns one document kind and optionally its structural container kind.
    public sealed class BuildingEditorFactory<T> where T : class, ISelectionEditor
    {
        readonly Dictionary<string,T> handlers = new();
        readonly Dictionary<string,System.Lazy<T>> deferred = new();
        readonly List<(T handler, BuildingNode node)> active = new();
        readonly List<(T handler, BuildingNode node)> next = new();

        readonly Dictionary<string,INodeViewFactory> views = new();

        public BuildingEditorFactory(IEnumerable<T> registrations, INodeViewFactory defaultView)
        {
            views.Add(defaultView.NodeKind,defaultView);
            foreach (var handler in registrations)
            {
                handlers.Add(handler.NodeKind,handler);
                views.Add(handler.NodeKind,handler);
                if (handler.ContainerKind != null) handlers.Add(handler.ContainerKind,handler);
            }
        }

        public bool Registered(string kind) => kind != null && (handlers.ContainsKey(kind) || deferred.ContainsKey(kind));
        public void Register(string kind, string containerKind, System.Func<T> create)
        {
            if (kind == null || views.ContainsKey(kind) || Registered(kind) ||
                (containerKind != null && (containerKind == kind || Registered(containerKind) || views.ContainsKey(containerKind))))
                throw new System.InvalidOperationException("Duplicate editor registration: " + kind);
            var entry = new System.Lazy<T>(create);
            deferred.Add(kind,entry);
            if (containerKind != null) deferred.Add(containerKind,entry);
        }
        public T For(string kind)
        {
            if (kind == null) return null;
            if (handlers.TryGetValue(kind,out var handler)) return handler;
            return deferred.TryGetValue(kind,out var entry) ? entry.Value : null;
        }

        public bool CapturesDrag(UnityEngine.Vector2 pixel)
        {
            foreach(var entry in active)
                if(entry.handler.IsEditing && entry.handler.CapturesDrag(pixel))return true;
            return false;
        }

        public bool IsEditing
        {
            get
            {
                foreach (var entry in active) if (entry.handler.IsEditing) return true;
                return false;
            }
        }

        public void CreateView(BuildingNode node, UnityEngine.GameObject root)
        {
            if (views.TryGetValue(node.Type,out var factory)) factory.CreateView(node,root);
            else if (For(node.Type) is T editor && editor.NodeKind == node.Type) editor.CreateView(node,root);
        }

        bool refreshing;
        BuildingNode requestedSelection;
        BuildingDocument requestedDocument;

        // A panel can change selection from its close/bind callback.
        public void Present(BuildingNode selected, BuildingDocument document)
        {
            requestedSelection = selected;
            requestedDocument = document;
            if (refreshing) return;
            refreshing = true;
            try
            {
                do
                {
                    selected = requestedSelection;
                    document = requestedDocument;
                    PresentSelection(selected,document);
                } while (requestedSelection != selected || requestedDocument != document);
            }
            finally { refreshing = false; }
        }

        void PresentSelection(BuildingNode selected, BuildingDocument document)
        {
            next.Clear();
            for (var node = selected; node != null; node = document.Find(node.parentId))
            {
                var handler = For(node.Type);
                if (handler == null || handler.NodeKind != node.Type || Contains(next,handler)) continue;
                next.Add((handler,node));
            }
            foreach (var old in active)
                if (!Contains(next,old.handler)) old.handler.ReleaseUI();
            active.Clear();
            active.AddRange(next);
            // Bind ancestors first so child editors can use the active parent panel.
            for (int i = active.Count - 1; i >= 0; --i)
            {
                var (handler,context) = active[i];
                handler.UpdateUI(selected,context);
                handler.RefreshContext(selected,context);
                handler.RefreshSelection(selected);
            }
        }
        public void PresentActions(BuildingNode selected)
        {
            foreach (var entry in active) entry.handler.RefreshActions(selected);
        }
        public void Release()
        {
            Present(null,null);
        }
        static bool Contains(List<(T handler, BuildingNode node)> entries, T handler)
        {
            foreach (var entry in entries) if (entry.handler == handler) return true;
            return false;
        }
    }
}
