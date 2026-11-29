using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CoralBayNext.Presentation
{
    [DefaultExecutionOrder(250)]
    public sealed class IslandGameSession : MonoBehaviour
    {
        const string HomeIsland="postmark";
        [SerializeField] ArrivalFlow flow;
        [SerializeField] ArrivalStationery interfacePrefab;
        [SerializeField] ArrivalGuidance guidance;
        ArrivalGuidance Guide { get; set; }
        bool Notebook => Guide?.NotebookAvailable ?? true;
        bool Building => Guide?.BuildingAvailable ?? true;
        bool Expanded => Guide?.ExpansionAvailable ?? true;

        IslandBuildingEditor build;
        IslandWalkMode walk;
        UnityEngine.UI.Button visitSite;
        float visitUntil;
        Vector3 visitPoint;
        IslandMapPanel localMap;
        InspirationPanel photos;
        ArrivalStationery view;
        InspirationBookView book;
        Action<InspirationDefinition> openMarkerPage;
        public InspirationBookView NotebookView => book;
        public InspirationPanel CapturePanel => photos;
        public InspirationDefinition CurrentPage(string id) => Pages().FirstOrDefault(entry=>entry.id==id);
        IslandChartView atlas;
        ConstructionListPanel construction;
        InspirationDefinition pendingPublication;
        bool ready, showingAtlas, showInvite, launching;
        bool walkPaused;
        float bannerUntil, inviteUntil;
        // Opening publications predate island-scoped receipts and were earned on Postmark.
        string PublicationReceipt(string islandId,string taskId)
        {
            if(islandId==HomeIsland && flow.Economy.HasReceipt("postcard/"+taskId))
                return "postcard/"+taskId;
            return "island-postcard/"+Uri.EscapeDataString(islandId)+"/"+Uri.EscapeDataString(taskId);
        }
        bool Published(string islandId,InspirationDefinition entry) =>
            flow.Economy.HasReceipt(PublicationReceipt(islandId,entry.id));
        public bool PublishedAtHome(string id) => flow.Economy.HasReceipt(PublicationReceipt(HomeIsland,id));
        public bool GameplayVisible => ready && !Modal && !photos.Busy && !localMap.panel.activeSelf && !(IslandWalkPlayer.Active && IslandWalkPlayer.Active.Paused);
        public bool Walking => walk.IsWalking;
        public IslandBuildingEditor BuildingEditor => build;
        public ArrivalStationery Interface => view;
        bool Modal => (view && view.PresetsOpen) || showingAtlas || book.gameObject.activeSelf || view.Reporting;
        IEnumerable<InspirationDefinition> Pages()
        {
            foreach(var entry in flow.islandController.CurrentIsland?.inspirations ?? Array.Empty<InspirationDefinition>())
                if(entry && (Guide==null || Guide.AllowPage(entry)))yield return entry;
        }

        void Start()
        {
            Guide=guidance && guidance.isActiveAndEnabled ? guidance : null;
            build=flow.islandWorld.buildingEditor;
            var scope=flow.islandController.islandScope;
            photos=scope.inspirations.panel;
            walk=FindFirstObjectByType<IslandWalkMode>(FindObjectsInactive.Include);
            localMap=flow.islandPage.GetComponentInChildren<IslandMapPanel>(true);
            view=Instantiate(interfacePrefab,transform,false);
            try
            {
                if(flow.Economy==null)throw new InvalidOperationException("经营存档读取失败");
                Guide?.Initialize(this);
            }
            catch(Exception e)
            {
                view.loadError.transform.parent.gameObject.SetActive(true);
                view.loadError.text="无法打开开篇存档\n"+e.Message;
                Debug.LogException(e,this);enabled=false;return;
            }
            view.Bind(AcceptLetter,ToggleBook,OpenBuild,EnterWalk,OpenMap,OpenAtlas,CollectIncome,CloseReport);
            var walkDrag = view.WalkButton.gameObject.AddComponent<WalkSpawnDrag>();
            walkDrag.Drop = point => { if (CanReturnToWalk && walk.TryEnterAt(point)) RefreshHud(); };
            visitSite = IslandBuildingEditor.PaperButton(build.close,view.transform,"到这里看看",VisitSite);
            var visitRect = (RectTransform)visitSite.transform;
            visitRect.anchorMin = visitRect.anchorMax = visitRect.pivot = new Vector2(.5f,0);
            visitRect.anchoredPosition = new Vector2(0,116);
            visitRect.sizeDelta = new Vector2(160,42);
            visitSite.gameObject.SetActive(false);
            build.VisitOffered += OfferVisit;
            view.BindPresets(() => OpenPresets(false), ClosePresets);
            book=view.notebook;
            book.Bind(CloseBook,StartPhoto,entry=>photos.IsCompleted(entry.id),CanPhotograph,photos.LoadPhotograph);
            openMarkerPage = OpenBook;
            atlas=view.atlas;
            atlas.Bind(flow,Travel,CloseAtlas,IslandUnlocked);
            view.localTab.onClick.AddListener(SwitchToLocalMap);
            view.atlasTab.onClick.AddListener(OpenAtlas);
            view.ShowMapTabs(false,false);
            construction=build.navigation.RootFor(IslandUINavigation.Section.Browse).GetComponentInChildren<ConstructionListPanel>(true);
            view.queue.onClick.AddListener(ToggleConstruction);
            if(Guide)build.CatalogFilter=Guide.AllowItem;
            localMap.CanOpen=()=>ready&&Expanded&&!Modal&&!photos.Busy&&!build.IsEditing;
            flow.EntryFinished+=Entered;photos.Submitted+=Submitted;
            photos.EditRequested+=OpenBuild;
            flow.islandController.IslandClosed+=Leaving;
            build.navigation.SectionChanged+=SectionChanged;
            view.resumeButton.onClick.AddListener(ResumeIsland);
            view.chooseMapButton.onClick.AddListener(ChooseMapFromTitle);
            if(!Guide) ShowTitle();
            else if(flow.islands.Any(i=>i.owned)) ResumeIsland();
            else if(Guide.ShowLetter) view.Letter(true);
            else OpenAtlas();
        }
        void ShowTitle()
        {
            view.titlePage.SetActive(true);
            view.resumeButton.interactable=flow.islands.Any(i=>i.owned);
            view.chooseMapButton.interactable=true;
        }
        void ResumeIsland()
        {
            if(launching)return;
            var last=flow.islandController.LastIslandId;
            int index=Array.FindIndex(flow.islands,i=>i.owned && i.definition.islandId==last);
            if(index<0)index=Array.FindIndex(flow.islands,i=>i.owned);
            if(index<0)return;
            view.resumeButton.interactable=view.chooseMapButton.interactable=false;
            Travel(index);
        }
        void ChooseMapFromTitle()
        {
            if(launching)return;
            view.titlePage.SetActive(false);
            OpenAtlas();
        }
        void AcceptLetter()
        {
            Guide?.AcceptLetter();
            view.Letter(false);OpenAtlas();
        }
        bool IslandUnlocked(ArrivalFlow.Island item) => item.owned || Guide==null || Guide.AllowIsland(item.definition);
        void ToggleConstruction()
        {
            if(ready && Building && !Modal && !photos.Busy && build.navigation.Current==IslandUINavigation.Section.Browse)
                construction.Toggle();
        }
        void OpenAtlas()
        {
            showInvite=false;view.Invite(false);view.HideBanner();
            if(ready && !Expanded)return;
            if(localMap.panel.activeSelf)localMap.Close();
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            showingAtlas=true;atlas.Open(ready || !Guide);
            RefreshHud();
        }
        void SwitchToLocalMap()
        {
            if(!ready || !showingAtlas || launching)return;
            CloseAtlas();
            OpenMap();
        }
        void CloseAtlas()
        {
            if(launching || (!ready && Guide && !flow.islands.Any(i=>i.owned)))return;
            showingAtlas=false;atlas.Hide();
            if(!ready){ShowTitle();return;}
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            RefreshHud();
        }
        void Travel(int index)
        {
            if(launching||index<0||index>=flow.islands.Length)return;
            var item=flow.islands[index];
            if(!IslandUnlocked(item))return;
            if(!item.owned && flow.Economy.Wallet<item.price)return;
            launching=true;atlas.SetBusy();RefreshHud();flow.TravelTo(index);
        }
        void Leaving(){visitUntil=0;pendingPublication=null;ready=false;view.HideBanner();view.Invite(false);view.ClosePresets();view.CloseReport();book.gameObject.SetActive(false);RefreshHud();}
        void Entered(bool success)
        {
            launching=false;
            view.titlePage.SetActive(false);
            if(!success){ready=false;showingAtlas=true;atlas.Open(true);atlas.ShowError("靠岸失败，可以再次登岛");RefreshHud();return;}
            ready=true;showingAtlas=false;atlas.Hide();
            walk.Enter();

            Guide?.Landfall();
            // A photo may have been filed just before the game quit, before listeners received the event.
            var islandId=flow.islandController.CurrentIsland.islandId;
            foreach(var p in Pages())
                if(p.publicationIncome>0 && photos.IsCompleted(p.id) && !Published(islandId,p) && !TryPay(p,out _))break;
            Guide?.OfferExpansion();
            RefreshHud();
        }
        void Update()
        {
            if(!ready)
            {
                if(showingAtlas && !launching && Keyboard.current?.escapeKey.wasPressedThisFrame==true && !atlas.ClosePreview())CloseAtlas();
                return;
            }
            if(view==null)return;
            if(view.Reporting)view.UpdatePublication();
            Guide?.UpdateArrival();
            if(bannerUntil>0&&Time.unscaledTime>=bannerUntil){bannerUntil=0;view.HideBanner();}
            if(showInvite&&Time.unscaledTime>=inviteUntil){showInvite=false;view.Invite(false);}
            bool paused=IslandWalkPlayer.Active&&IslandWalkPlayer.Active.Paused;
            if(paused!=walkPaused){walkPaused=paused;RefreshHud();}
            HandleShortcuts();
            HandleBrowsePathClick();
            // Photo review and cancellation can also be entered from the shutter keyboard shortcuts.
            if(photos.Busy!=lastPhotoBusy){lastPhotoBusy=photos.Busy;RefreshHud();}
            if(Expanded && Time.unscaledTime>=nextIncomeUpdate){nextIncomeUpdate=Time.unscaledTime+1;RefreshHud();}
        }
        float nextIncomeUpdate;
        string pressedPath;
        Vector2 pressPosition;
        void HandleBrowsePathClick()
        {
            var mouse=Mouse.current;
            if(mouse==null || launching || !CanReturnToWalk || !GameplayVisible ||
                (UnityEngine.EventSystems.EventSystem.current && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()))
            {
                pressedPath=null;
                return;
            }
            var pointer=mouse.position.ReadValue();
            if(mouse.leftButton.wasPressedThisFrame)
            {
                pressPosition=pointer;
                pressedPath=build.PathAt(pointer);
            }
            if(pressedPath==null)return;
            if((pointer-pressPosition).sqrMagnitude>25f || mouse.rightButton.isPressed || mouse.middleButton.isPressed)
            {
                pressedPath=null;
                return;
            }
            if(!mouse.leftButton.wasReleasedThisFrame)return;
            string id=pressedPath;
            pressedPath=null;
            if(build.PathAt(pointer)!=id)return;
            OpenBuild();
            if(build.IsEditing)build.SelectNode(id);
        }
        void LateUpdate()
        {
            if (!view || !book) return;
            bool showVisit = visitUntil > Time.unscaledTime && CanReturnToWalk && GameplayVisible;
            if (showVisit)
            {
                var screen = walk.sceneCamera.WorldToScreenPoint(visitPoint);
                showVisit = screen.z > 0 && walk.sceneCamera.pixelRect.Contains(screen);
            }
            if (visitSite.gameObject.activeSelf != showVisit) visitSite.gameObject.SetActive(showVisit);
            bool browse = !launching && GameplayVisible && Notebook && build.navigation.Current == IslandUINavigation.Section.Browse;
            foreach (var marker in GodViewMarker.Live)
                marker.Present(browse && flow.islandWorld.worldRoot && marker.transform.IsChildOf(flow.islandWorld.worldRoot.transform),
                    view.viewpointPrefab, view.transform, walk.sceneCamera, openMarkerPage);
        }
        bool lastPhotoBusy;
        void HandleShortcuts()
        {
            var keys=Keyboard.current;
            if(view.PresetsOpen){if(keys?.escapeKey.wasPressedThisFrame==true)ClosePresets();return;}
            if(keys==null||launching||(walk.Backpack&&walk.Backpack.Open))return;
            if(book.gameObject.activeSelf)
            {
                if(keys[ArrivalStationery.BookKey].wasPressedThisFrame||keys.escapeKey.wasPressedThisFrame)CloseBook();
                return;
            }
            if(showingAtlas||view.Reporting)
            {
                if(keys.escapeKey.wasPressedThisFrame){if(showingAtlas){if(!atlas.ClosePreview())CloseAtlas();}else CloseReport();}
                else if(showingAtlas && keys[ArrivalStationery.MapKey].wasPressedThisFrame)SwitchToLocalMap();
                return;
            }
            if(walkPaused||photos.Busy||build.IsEditing)return;
            if (keys.escapeKey.wasPressedThisFrame)
                foreach (var marker in GodViewMarker.Live) if (marker.CloseDetails()) return;
            if(localMap.panel.activeSelf)
            {
                if(keys[ArrivalStationery.MapKey].wasPressedThisFrame)localMap.Close();
                else if(keys[ArrivalStationery.AtlasKey].wasPressedThisFrame&&Expanded)OpenAtlas();
                return;
            }
            if(!Notebook)return;
            if(keys.jKey.wasPressedThisFrame)ToggleConstruction();
            else if(keys[ArrivalStationery.BookKey].wasPressedThisFrame)ToggleBook();
            else if(keys[ArrivalStationery.BuildKey].wasPressedThisFrame)OpenBuild();
            else if(keys[ArrivalStationery.MapKey].wasPressedThisFrame)OpenMap();
            else if(keys[ArrivalStationery.AtlasKey].wasPressedThisFrame&&showInvite)OpenAtlas();
            else if(keys[ArrivalStationery.WalkKey].wasPressedThisFrame)EnterWalk();
            else if(keys[ArrivalStationery.IncomeKey].wasPressedThisFrame)CollectIncome();
        }
        void CollectIncome()
        {
            if(Expanded&&flow.Economy.GetIsland(flow.islandController.CurrentIsland.islandId).Unclaimed>=1)
                flow.CollectSelected();
        }
        void SectionChanged(IslandUINavigation.Section section)=>RefreshHud();
        bool CanReturnToWalk => ready && Building && !walk.IsWalking &&
            build.navigation.Current==IslandUINavigation.Section.Browse && !Modal && !photos.Busy;
        public void RefreshHud()
        {
            if(!atlas)return;
            var section=build.navigation.Current;
            if(walk.Backpack)walk.Backpack.Unlocked=ready && (Guide?.InventoryAvailable ?? true);
            bool open=ready&&Notebook&&!walkPaused&&!Modal&&!photos.Busy;
            bool browseOrWalk=section==IslandUINavigation.Section.Browse||section==IslandUINavigation.Section.Walk;
            long income=ready?(long)flow.Economy.GetIsland(flow.islandController.CurrentIsland.islandId).Unclaimed:0;
            view.Hud(open&&browseOrWalk,Building,CanReturnToWalk,Expanded,
                Guide!=null && Pages().Any(p=>Guide.Unread(p.id)),Guide?.NewTools ?? false,income);
            view.ShowPresetEntry(open && browseOrWalk && Expanded);
            view.queue.gameObject.SetActive(open && Building && section==IslandUINavigation.Section.Browse);
            view.ShowMapTabs(ready && Expanded && !launching && (showingAtlas || section==IslandUINavigation.Section.Map),showingAtlas);
            view.Invite(open&&browseOrWalk&&showInvite);
        }
        public bool OpenPresets(bool newlyUnlocked)
        {
            if (!ready || !Expanded || Modal || photos.Busy || build.IsEditing || localMap.panel.activeSelf) return false;
            if (walkPaused || (walk.Backpack && walk.Backpack.Open)) return false;
            if(!view.OpenPresets(build.Presets, build.Available,
                newlyUnlocked && Guide ? (System.Func<BuildingDefinition,bool>)Guide.NewPreset : null)) return false;
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            RefreshHud();
            return true;
        }
        void ClosePresets()
        {
            view.ClosePresets();
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            RefreshHud();
        }
        void ToggleBook()
        {
            if(book.gameObject.activeSelf){CloseBook();return;}
            OpenBook(null);
        }
        void OpenBook(InspirationDefinition focus)
        {
            if(!ready||!Notebook||Modal||photos.Busy||build.IsEditing||localMap.panel.activeSelf)return;
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            view.HideBanner();book.Open(Pages(),focus);
            Guide?.ReadPages(Pages().Select(p=>p.id));
            RefreshHud();
        }
        void CloseBook()
        {
            book.gameObject.SetActive(false);
            Guide?.BookClosed();
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            RefreshHud();
        }
        void OpenBuild()
        {
            if(!ready||!Building||Modal||photos.Busy)return;
            if(walk.IsWalking)walk.Exit();
            Guide?.BuildOpened();view.HideBanner();
            build.BeginEditing();RefreshHud();
        }
        void OfferVisit(Vector3 point)
        {
            visitPoint = point;
            visitUntil = Time.unscaledTime + 12;
        }

        void VisitSite()
        {
            var screen = walk.sceneCamera.WorldToScreenPoint(visitPoint);
            if (CanReturnToWalk && screen.z > 0 && walk.TryEnterAt(screen))
            {
                visitUntil = 0;
                RefreshHud();
            }
        }

        void EnterWalk(){if(CanReturnToWalk)walk.Enter();RefreshHud();}
        void OpenMap(){if(ready&&Expanded&&!Modal&&!photos.Busy)localMap.Open();RefreshHud();}
        bool CanPhotograph(InspirationDefinition entry) => Guide == null || Guide.AllowPhotography(entry);
        void StartPhoto(InspirationDefinition entry)
        {
            if(!Pages().Contains(entry)||!CanPhotograph(entry))return;
            CloseBook();view.HideBanner();
            if(!walk.IsWalking)walk.Enter();
            photos.BeginTask(entry, walk.Backpack);RefreshHud();
        }
        bool Pay(InspirationDefinition entry)
        {
            var islandId=flow.islandController.CurrentIsland.islandId;
            return entry.publicationIncome>0 && flow.Economy.PublishOnce(islandId,PublicationReceipt(islandId,entry.id),
                entry.publicationIncome,entry.publicationViews,entry.publicationBookings,DateTime.UtcNow);
        }
        bool TryPay(InspirationDefinition entry,out bool paid)
        {
            paid=false;
            try { paid=Pay(entry);Guide?.ReadUnlocks();pendingPublication=null;return true; }
            catch(Exception error)
            {
                Debug.LogException(error,this);
                pendingPublication=entry;
                view.PaymentFailed(entry,photos.LastPhotograph);
                if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
                RefreshHud();
                return false;
            }
        }
        void Submitted(string id)
        {
            var entry=Pages().FirstOrDefault(t=>t.id==id);if(!entry)return;
            if(!TryPay(entry,out bool paid))return;
            view.Report(entry,photos.LastPhotograph,paid);
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            RefreshHud();
        }
        void CloseReport()
        {
            if(pendingPublication)
            {
                var entry=pendingPublication;
                if(TryPay(entry,out bool paid))view.Report(entry,photos.LastPhotograph,paid);
                return;
            }
            if(!view.PublicationReady)return;
            view.CloseReport();
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            Guide?.ReportClosed(Pages().Select(p=>p.id));
            RefreshHud();
        }
        public void AnnounceExpansion()
        {
            showInvite=true;inviteUntil=Time.unscaledTime+12;
            Notify("一封来自群岛的邀请","可以去挑下一座岛了");RefreshHud();
        }
        public void Notify(string line,string title){view.Banner(line,title);bannerUntil=Time.unscaledTime+3.5f;}
        void OnDestroy()
        {
            if (build) build.VisitOffered -= OfferVisit;
            if(flow){flow.EntryFinished-=Entered;if(flow.islandController)flow.islandController.IslandClosed-=Leaving;}
            if(photos){photos.Submitted-=Submitted;photos.EditRequested-=OpenBuild;}
            if(build){build.CatalogFilter=null;if(build.navigation)build.navigation.SectionChanged-=SectionChanged;}
            if(localMap)localMap.CanOpen=null;
        }
    }
}
