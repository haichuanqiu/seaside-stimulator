using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CoralBayNext.Model.Buildings;
using CoralBayNext.Simulation;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Owned by the island scope. The metadata file contains no building data or scene objects.
    internal sealed class IslandMetadataSession : IDisposable
    {
        readonly IslandMetadataStore store;
        readonly IslandBuildingEditor editor;
        readonly BuildingSession session;
        readonly List<string> additions = new();
        public IslandMetadata Data { get; }

        static bool IsStorageError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidDataException;

        public IslandMetadataSession(IslandMetadataStore store, string id, IslandBuildingEditor editor)
        {
            this.editor = editor;
            session = editor.Session;
            try
            {
                Data = store.Read();
                this.store = store;
            }
            catch (Exception e) when (IsStorageError(e))
            {
                // Leave the unreadable file intact. The current layout can still provide an arrival point.
                Debug.LogWarning(GameText.Get("IslandMetadataSession.IslandMetadataSession.message") + e.Message);
                Data = new IslandMetadata { islandId = id };
            }
            OnSaved(id, session.Document);
            editor.LayoutSaved += OnSaved;
            session.Changed += TrackAdditions;
        }

        void TrackAdditions()
        {
            if (session.ChangedItem != null)
            {
                Track(session.ChangedItem);
                return;
            }
            foreach (var node in session.Document.nodes) Track(node);
        }

        void Track(BuildingNode node)
        {
            if (ArrivalDockDefinition.IsDock(node) && !Data.dockOrder.Contains(node.id) && !additions.Contains(node.id))
                additions.Add(node.id);
        }

        void OnSaved(string id, BuildingDocument document)
        {
            if (id != Data.islandId) return;
            // Preserve placement order even if removal swapped a packed node into an earlier slot.
            Data.dockOrder.AddRange(additions);
            additions.Clear();
            Data.ReconcileDocks(document.nodes.Where(ArrivalDockDefinition.IsDock).Select(n => n.id));
            try { store?.Save(Data); }
            catch (Exception e) when (IsStorageError(e))
            {
                Debug.LogWarning("岛屿信息写入失败，建筑布局仍独立保存。" + e.Message);
            }
        }

        public void Dispose()
        {
            editor.LayoutSaved -= OnSaved;
            session.Changed -= TrackAdditions;
        }
    }
}
