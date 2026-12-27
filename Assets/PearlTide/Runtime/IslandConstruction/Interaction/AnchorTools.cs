using UnityEngine;

namespace PearlTide.Presentation
{
    internal interface IAnchorTool
    {
        bool Active { get; }
        bool Begin(Vector2 pointer);
        void Drag();
        void Cancel();
        void Draw();
    }

    // Hit-test in registration order. A captured handle owns the gesture until release.
    internal sealed class AnchorTools
    {
        readonly IAnchorTool[] tools;
        internal AnchorTools(params IAnchorTool[] tools) => this.tools = tools;
        IAnchorTool Current
        {
            get
            {
                foreach (var tool in tools) if (tool.Active) return tool;
                return null;
            }
        }
        internal bool Active => Current != null;
        internal bool Begin(Vector2 pointer)
        {
            foreach (var tool in tools) if (tool.Begin(pointer)) return true;
            return false;
        }
        internal bool Drag()
        {
            var tool = Current;
            if (tool == null) return false;
            tool.Drag();
            return true;
        }
        internal bool Cancel()
        {
            var tool = Current;
            if (tool == null) return false;
            tool.Cancel();
            return true;
        }
        internal void Draw()
        {
            foreach (var tool in tools) tool.Draw();
        }
    }
}
