using System.Collections.Generic;
using PearlTide.Presentation;
namespace PearlTide.Director
{
    public sealed class ArrivalDirector : ArrivalGuidance
    {
        ArrivalChapter chapter;
        public override bool ShowLetter => false;
        public override bool NotebookAvailable => true;
        public override bool BuildingAvailable => true;
        public override bool ExpansionAvailable => true;
        public override bool NewTools => false;
        public override bool AllowIsland(ArrivalIslandDefinition island) => true;
        public override bool AllowPage(InspirationDefinition entry) => true;
        public override bool Unread(string id) => !chapter.readPages.Contains(id);
        public override void Initialize(IslandGameSession owner) => chapter=ArrivalChapter.Load();
        public override void ReadPages(IEnumerable<string> ids)
        {
            foreach(var id in ids) if(Unread(id)) chapter.readPages.Add(id);
            chapter.Save();
        }
        public override void AcceptLetter(){}
        public override void Landfall(){}
        public override void UpdateArrival(){}
        public override void BookClosed(){}
        public override void BuildOpened(){}
        public override void ReadUnlocks(){}
        public override void OfferExpansion(){}
        public override void ReportClosed(IEnumerable<string> ids){}
    }
}
