using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Optional opening chapter. The session provides unrestricted access when it is absent.
    public abstract class ArrivalGuidance : MonoBehaviour
    {
        public abstract bool ShowLetter { get; }
        public abstract bool NotebookAvailable { get; }
        public virtual bool NewPreset(BuildingDefinition item) => false;
        public virtual bool InventoryAvailable => true;
        public abstract bool BuildingAvailable { get; }
        public abstract bool AllowItem(BuildingDefinition item);
        public abstract bool AllowIsland(ArrivalIslandDefinition island);
        public virtual bool AllowPhotography(InspirationDefinition entry) => true;
        public abstract bool AllowPage(InspirationDefinition entry);
        public abstract bool ExpansionAvailable { get; }
        public abstract bool NewTools { get; }
        public abstract bool Unread(string id);
        public abstract void Initialize(IslandGameSession session);
        public abstract void AcceptLetter();
        public abstract void Landfall();
        public abstract void UpdateArrival();
        public abstract void ReadPages(IEnumerable<string> ids);
        public abstract void BookClosed();
        public abstract void BuildOpened();
        public abstract void ReadUnlocks();
        public abstract void OfferExpansion();
        public abstract void ReportClosed(IEnumerable<string> ids);
    }
}
