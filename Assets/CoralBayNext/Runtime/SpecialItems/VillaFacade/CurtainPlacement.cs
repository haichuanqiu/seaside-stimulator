using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    internal sealed class CurtainPlacement
    {
        readonly BuildingSession session;
        readonly Func<string, BuildingDefinition> definitionFor;

        public CurtainPlacement(BuildingSession session, Func<string, BuildingDefinition> definitionFor)
        {
            this.session = session;
            this.definitionFor = definitionFor;
        }

        internal static bool IsCurtainHost(BuildingDefinition d) =>
            d is CurtainFixtureDefinition { curtainRailWidth: > 0, curtainDrop: > 0 } && !((CurtainFixtureDefinition)d).Includes<CurtainPart>();

        internal static bool TryCurtainFit(BuildingDefinition fabric, BuildingDefinition host, ItemNode window,
            out Vector3 position, out Vector3 size)
        {
            position = window.transform.position;
            size = window.dimensions * window.transform.scale;
            if (!IsCurtainHost(host) || fabric is not CurtainFixtureDefinition { curtainRailWidth: > 0, curtainDrop: > 0 } source)
                return false;
            var target = (CurtainFixtureDefinition)host;
            var rail = Vector3.Scale(size,target.curtainRailCenter);
            size.x *= target.curtainRailWidth / source.curtainRailWidth;
            size.y *= target.curtainDrop / source.curtainDrop;
            position += Quaternion.Euler(0,window.transform.yaw,0) * (rail - Vector3.Scale(size,source.curtainRailCenter));
            return true;
        }

        internal static void RestoreCurtainFits(BuildingDocument doc, Func<string,BuildingDefinition> definitionFor)
        {
            foreach (var curtain in doc.nodes.OfType<ItemNode>())
            {
                if (curtain.Get<CurtainPart>()?.windowId == null) continue;
                if (doc.Find(curtain.Get<CurtainPart>()?.windowId) is ItemNode window &&
                    TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var position,out var size))
                    ApplyCurtainFit(curtain,window,position,size);
                else curtain.RequirePart<CurtainPart>().Release(curtain);
            }
        }

        internal void FitCurtain(ItemNode curtain, ItemNode window)
        {
            if (TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var position,out var size))
                ApplyCurtainFit(curtain,window,position,size);
        }

        static void ApplyCurtainFit(ItemNode curtain, ItemNode window, Vector3 position, Vector3 size)
        {
            curtain.RequirePart<CurtainPart>().windowId = window.id;
            curtain.parentId = window.parentId;
            curtain.transform.position = position;
            curtain.transform.yaw = window.transform.yaw;
            curtain.dimensions = size / curtain.transform.scale;
        }

        internal void SnapCurtain(BuildingDocument doc, ItemNode curtain, Vector3 freeSize, string exclude = null)
        {
            ItemNode best = null;
            float distance = .35f * .35f;
            foreach (var node in doc.nodes)
            {
                if (node is not ItemNode window || window.id == exclude || window.parentId != curtain.parentId) continue;
                if (!TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var position,out _)) continue;
                float d = (position - curtain.transform.position).sqrMagnitude;
                if (d > distance) continue;
                best = window;
                distance = d;
            }
            if (best == null) return;
            curtain.RequirePart<CurtainPart>().freeDimensions = freeSize;
            FitCurtain(curtain,best);
        }

        internal void ResolveCurtains(BuildingDocument doc)
        {
            foreach (var curtain in doc.nodes.OfType<ItemNode>())
            {
                if (!curtain.Has<CurtainPart>()) continue;
                var old = session.Document.Find(curtain.id) as ItemNode;
                bool moved = old != null && (old.transform.position != curtain.transform.position || old.parentId != curtain.parentId);
                if (curtain.Get<CurtainPart>()?.windowId is {} host)
                {
                    if (doc.Find(host) is ItemNode window && TryCurtainFit(definitionFor(curtain.itemId),definitionFor(window.itemId),window,out var anchor,out _) &&
                        (!moved || (curtain.parentId == window.parentId &&
                        (curtain.transform.position - anchor).sqrMagnitude <= .5f * .5f)))
                    {
                        FitCurtain(curtain,window);
                        continue;
                    }
                    curtain.RequirePart<CurtainPart>().Release(curtain);
                    if (moved) SnapCurtain(doc,curtain,curtain.dimensions,host);
                }
                else if (moved) SnapCurtain(doc,curtain,curtain.dimensions);
            }
        }
    }
}
