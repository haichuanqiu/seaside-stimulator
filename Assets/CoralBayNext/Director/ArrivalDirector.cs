using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Presentation;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using static CoralBayNext.Director.ArrivalChapter;

namespace CoralBayNext.Director
{
    public sealed class ArrivalDirector : ArrivalGuidance
    {
        IslandGameSession session;
        ArrivalChapter chapter;
        float revealAt;
        bool revealed, followups, expanded;
        [SerializeField] ArrivalThought thoughtPrefab;
        ArrivalThought thought;
        SlideRecordingDefinition slidePage;
        IslandWalkPlayer trialPlayer;
        bool closingThought, unlocksLoaded;
        static bool GuidedPage(string page) => page is "sea-window" or "parasol-sunset" or "long-slide" or "shore-and-water" or "branch-houses";
        void LateUpdate()
        {
            var walker = IslandWalkPlayer.Active;
            if (walker != trialPlayer)
            {
                if (trialPlayer) trialPlayer.SlideEnded -= TrialFinished;
                trialPlayer = walker;
                if (walker) walker.SlideEnded += TrialFinished;
            }
            bool readingFirstPage = chapter?.step == Step.Notebook && session && session.NotebookView &&
                session.NotebookView.gameObject.activeInHierarchy;
            string page = session && session.NotebookView && session.NotebookView.gameObject.activeInHierarchy
                ? session.NotebookView.SelectedId : null;
            bool followupPage = GuidedPage(page);
            string active = page != null ? (followupPage ? page : null) :
                chapter?.guidedPostcard ?? (chapter?.guidingWindow == true ? "sea-window" : null);
            bool followup = followups && active != null && !session.PublishedAtHome(active);
            if (!session || !thoughtPrefab || chapter == null || (followups && !followup) ||
                (!readingFirstPage && !(followup && followupPage) && (chapter.step != Step.Building || !session.GameplayVisible)) ||
                session.BuildingEditor.CurrentIslandId != "postmark")
            {
                if(thought) thought.gameObject.SetActive(false);
                return;
            }
            if (!thought) thought=Instantiate(thoughtPrefab,session.Interface.GetComponentInParent<Canvas>().rootCanvas.transform,false);
            if (followup)
            {
                switch(active)
                {
                    case "sea-window": thought.PresentWindow(session,followupPage); break;
                    case "parasol-sunset": thought.PresentSunset(session,followupPage); break;
                    case "long-slide":
                        if(!slidePage)slidePage=session.CurrentPage(active) as SlideRecordingDefinition;
                        if(slidePage)thought.PresentSlide(session,followupPage,chapter.shortSlideId,slidePage.requiredSlideDistance);
                        break;
                    default: thought.PresentScenery(session,followupPage,active); break;
                }
            }
            else if (readingFirstPage) thought.PromptBookClose(session.NotebookView);
            else thought.Present(session);
        }
        void OnDisable(){if(thought)thought.gameObject.SetActive(false);}
        void OnDestroy()
        {
            if(session && session.BuildingEditor)session.BuildingEditor.LayoutSaved-=LayoutSaved;
            if(trialPlayer)trialPlayer.SlideEnded-=TrialFinished;
            if(thought)Destroy(thought.gameObject);
        }

        public override bool ShowLetter => chapter.step == Step.Letter;
        public override bool NotebookAvailable => chapter.step >= Step.Notebook;
        public override bool InventoryAvailable => followups;
        public override bool BuildingAvailable => chapter.step >= Step.Building;
        public override bool NewPreset(BuildingDefinition item) => expanded &&
            (item.id is "water-slide" or "blue-swim-ring" or "coral-swim-ring");
        public override bool AllowItem(BuildingDefinition item) => NewPreset(item) || item.id is "ladder" or "wood-pole" or "hammock" or "hanging-chair" or "beach-ball" or "slatted-wood-table" || item.id=="starter-cottage" || item.id=="boardwalk" || item.id=="boardwalk-open" || item.id=="flagstone-path" || item.id is "railing" or "timber-railing" ||
            followups && (item.id=="villa-window" || item.id=="glass-floor" || item.id=="sun-umbrella");
        public override bool AllowIsland(ArrivalIslandDefinition island) => expanded || island.islandId=="postmark";
        public override bool AllowPage(InspirationDefinition entry) => expanded || entry.id=="first-cottage" ||
            followups && (entry.id=="parasol-sunset" || entry.id=="sea-window");
        public override bool ExpansionAvailable => expanded;
        public override bool NewTools => !chapter.openedTools;
        public override bool Unread(string id) => !chapter.readPages.Contains(id);

        public override void Initialize(IslandGameSession owner)
        {
            session=owner;
            chapter=ArrivalChapter.Load();
            owner.BuildingEditor.LayoutSaved+=LayoutSaved;

            ReadUnlocks();
        }
        void TrialFinished(WalkSlide slide,float distance)
        {
            if(session.BuildingEditor.CurrentIslandId!="postmark" || chapter.guidedPostcard!="long-slide" ||
                session.PublishedAtHome("long-slide"))return;
            var entry=session.CurrentPage("long-slide") as SlideRecordingDefinition;
            var view=slide.GetComponentInParent<NodeView>();
            if(!entry || !view || !(session.BuildingEditor.SavedLayout?.Find(view.Id) is SlideNode node))return;
            string shortId=distance<entry.requiredSlideDistance ? node.id : null;
            if(shortId==chapter.shortSlideId)return;
            chapter.shortSlideId=shortId;
            chapter.Save();
        }
        void LayoutSaved(string island, BuildingDocument layout)
        {
            if(island=="postmark" && !string.IsNullOrEmpty(chapter.shortSlideId) &&
                (!(layout.Find(chapter.shortSlideId) is SlideNode) || (session.CurrentPage("long-slide") is SlideRecordingDefinition page &&
                 ArrivalThought.SlideReaches(session.BuildingEditor,chapter.shortSlideId,page.requiredSlideDistance))))
            {
                chapter.shortSlideId=null;
                chapter.Save();
            }
            RecordBuiltHouse(island,layout);
        }
        void RecordBuiltHouse(string island, BuildingDocument layout)
        {
            if(island!="postmark" || chapter.firstCottageBuilt || !ArrivalThought.HasConnectedHouse(layout)) return;
            chapter.firstCottageBuilt=true;
            chapter.Save();
        }
        public override bool AllowPhotography(InspirationDefinition entry)
        {
            var editor=session.BuildingEditor;
            if (editor.CurrentIslandId=="postmark" && !expanded)
            {
                if (entry.id=="sea-window")
                    return session.PublishedAtHome(entry.id) || ArrivalThought.HasWindow(editor.SavedLayout);
                if (entry.id=="parasol-sunset")
                    return session.PublishedAtHome(entry.id) || ArrivalThought.HasUmbrella(editor.SavedLayout);
            }
            if(entry.id!="first-cottage" || followups || chapter.firstCottageBuilt) return true;
            if(editor.SavedLayout!=lastCheckedLayout){
                lastCheckedLayout=editor.SavedLayout;
                RecordBuiltHouse(editor.CurrentIslandId,lastCheckedLayout);
            }
            return chapter.firstCottageBuilt;
        }
        CoralBayNext.Model.Buildings.BuildingDocument lastCheckedLayout;
        public override void ReadUnlocks()
        {
            bool alreadyPublished = followups;
            followups=session.PublishedAtHome("first-cottage");
            closingThought |= unlocksLoaded && !alreadyPublished && followups;
            unlocksLoaded = true;
            expanded=followups && session.PublishedAtHome("parasol-sunset") && session.PublishedAtHome("sea-window");
        }
        public override void AcceptLetter(){chapter.step=Step.ChoosingIsland;chapter.Save();}
        public override void Landfall()
        {
            if(chapter.step>Step.Landfall)return;
            chapter.step=Step.Landfall;chapter.Save();
            revealed=false;revealAt=Time.unscaledTime+2.6f;
        }
        public override void UpdateArrival()
        {
            if (expanded && !chapter.presetRevealShown && session.OpenPresets(true))
            {
                chapter.presetRevealShown=true;
                chapter.Save();
            }
            if(chapter.step!=Step.Landfall || Time.unscaledTime<revealAt)return;
            if(!revealed)
            {
                revealed=true;revealAt=Time.unscaledTime+2.8f;
                session.Notify("新的灵感","水上屋子");
                return;
            }
            chapter.step=Step.Notebook;chapter.Save();session.RefreshHud();
        }
        public override void ReadPages(IEnumerable<string> ids)
        {
            foreach(var id in ids)if(Unread(id))chapter.readPages.Add(id);
            chapter.Save();
        }
        public override void BookClosed()
        {
            if(chapter.step==Step.Notebook)
            {
                chapter.step=Step.Building;chapter.Save();session.Notify("新的工具","可以搭建第一间水屋了");
                return;
            }
            if(session.BuildingEditor.CurrentIslandId!="postmark")return;
            var page=session.NotebookView.SelectedId;
            string next=GuidedPage(page) && !session.PublishedAtHome(page) ? page : null;
            if(next==chapter.guidedPostcard && !chapter.guidingWindow)return;
            chapter.guidedPostcard=next;chapter.guidingWindow=false;chapter.Save();
        }
        public override void BuildOpened(){chapter.openedTools=true;chapter.Save();}
        public override void OfferExpansion()
        {
            if(!expanded || chapter.expansionAnnounced)return;
            chapter.expansionAnnounced=true;chapter.Save();session.AnnounceExpansion();
        }
        public override void ReportClosed(IEnumerable<string> ids)
        {
            if(closingThought){closingThought=false;session.Notify("心里想","嗯，这间水屋看起来真不错。要是再添点什么就好了……");return;}
            if(expanded && !chapter.expansionAnnounced)OfferExpansion();
            else if(followups && !expanded && ids.Any(Unread))session.Notify("手记添了新页","伞下的落日   ·   一扇海景窗");
        }
    }
}
