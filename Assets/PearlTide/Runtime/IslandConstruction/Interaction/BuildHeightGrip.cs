using System;
using PearlTide.Model.Buildings;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Preview only on the captured component. A release commits one edit to the same item.
    internal sealed class BuildHeightGrip<T> where T : Component
    {
        readonly float hitRadius;
        readonly string label;
        readonly Func<T, Vector3> anchor;
        readonly Func<T, float> read;
        readonly Action<T, float> preview;
        readonly Func<T, Vector3, float> toHeight;
        readonly Action<ItemNode, float> write;
        CurveScreenHandles.HeightDrag handle;
        Vector3 origin;
        float initial;
        T target;
        string targetId;
        internal bool Active => target;
        internal bool Hits(Camera camera,T selected,Vector2 pointer)=>selected &&
            (CurveScreenHandles.Distance(camera,anchor(selected),pointer)<=hitRadius ||
             handle.HitsArrow(camera,anchor(selected),pointer));

        internal BuildHeightGrip(float hitRadius, string label, Func<T, Vector3> anchor, Func<T, float> read,
            Action<T, float> preview, Func<T, Vector3, float> toHeight, Action<ItemNode, float> write)
        {
            this.hitRadius = hitRadius;
            this.label = label;
            this.anchor = anchor;
            this.read = read;
            this.preview = preview;
            this.toHeight = toHeight;
            this.write = write;
        }

        internal bool Cancel()
        {
            if (!target) return false;
            preview(target, initial);
            target = null;
            targetId = null;
            return true;
        }

        internal bool Edit(Camera camera, BuildingSession session, string id, T selected)
        {
            if (target && (target != selected || id != targetId)) Cancel();
            var mouse = IslandPointer.current;
            if (!selected || !camera || mouse == null) return Cancel();
            var pointer = mouse.position.ReadValue();
            if (!target)
            {
                if (!mouse.leftButton.wasPressedThisFrame || IslandPointer.OverUI) return false;
                origin = anchor(selected);
                bool hit = CurveScreenHandles.Distance(camera, origin, pointer) <= hitRadius;
                if (!handle.Begin(camera, origin, pointer, hit)) return false;
                target = selected;
                targetId = id;
                initial = read(selected);
            }

            preview(selected, toHeight(selected, handle.Position(origin, pointer)));
            if (!mouse.leftButton.wasReleasedThisFrame) return true;
            float value = read(selected);
            target = null;
            targetId = null;
            if (!Mathf.Approximately(value, initial))
            {
                try
                {
                    session.Execute(GameText.Get(label), doc => write((ItemNode)doc.Require(id), value));
                }
                catch
                {
                    if (selected) preview(selected, initial);
                    throw;
                }
            }
            return true;
        }

        internal void Draw(Camera camera, T selected)
        {
            if (selected) handle.DrawGrip(camera, anchor(selected), target == selected);
        }
    }
}
