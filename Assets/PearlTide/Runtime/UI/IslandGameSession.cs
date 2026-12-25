using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    [DefaultExecutionOrder(250)]
    public sealed partial class IslandGameSession : MonoBehaviour
    {
        public enum ControlMode
        {
            [InspectorName("电脑 UI")] Desktop,
            [InspectorName("移动 UI")] Mobile
        }

        [Header("操作方式")]
        [SerializeField, Tooltip("移动 UI 支持触摸，也可在编辑器中用鼠标模拟单指。")]
        ControlMode controls = ControlMode.Desktop;
        [SerializeField, Range(.25f,2f), InspectorName("LOD 距离比例"), Tooltip("1 为原距离，0.5 为一半距离。影响植被、三角梅和 LODGroup。")]
        float lodDistanceScale=1f;
        internal static float DetailScale { get; private set; }=1f;
        internal bool TouchBuilding => ready && !roaming && build && build.IsEditing && GameplayVisible;
        internal bool OrbitOnDrag(Vector2 pixel) => TouchBuilding && build.FreeCameraDrag(pixel);
        internal bool TouchEnabled => isActiveAndEnabled && controls == ControlMode.Mobile;
        void Awake()
        {
            DetailScale=Mathf.Clamp(lodDistanceScale,.25f,2f);
            gameObject.AddComponent<IslandTouchInput>().Bind(this);
        }

        public string HomeIsland => flow.catalog.startingIsland.islandId;
        [SerializeField] ArrivalFlow flow;
        [SerializeField] ArrivalStationery interfacePrefab;
        [SerializeField] ArrivalGuidance guidance;
        ArrivalGuidance Guide { get; set; }
        bool Notebook => Guide?.NotebookAvailable ?? true;
        bool Building => Guide?.BuildingAvailable ?? true;
        bool Expanded => Guide?.ExpansionAvailable ?? true;

        IslandBuildingEditor build;
        UnityEngine.UI.CanvasScaler buildScaler;
        Vector2 baseResolution;

        void ScaleTouchCanvas()
        {
            if(!buildScaler || Screen.height<=0)return;
            var resolution=baseResolution;
            if(TouchEnabled && build.IsEditing)
            {
                // Preserve the complete ten-item strip and enough height for the inspector.
                float match=buildScaler.matchWidthOrHeight;
                float scale=Mathf.Pow(Screen.width/baseResolution.x,1-match)*Mathf.Pow(Screen.height/baseResolution.y,match);
                float limit=Mathf.Min(Screen.width/1580f,Screen.height/730f);
                resolution/=Mathf.Min(1.17f,limit/scale);
            }
            if(buildScaler.referenceResolution!=resolution)buildScaler.referenceResolution=resolution;
        }
        [SerializeField] IslandWalkMode walk;
        [SerializeField] IslandMapPanel localMap;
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
        static string PublicationReceipt(string islandId,string taskId) =>
            "island-postcard/"+Uri.EscapeDataString(islandId)+"/"+Uri.EscapeDataString(taskId);

        bool Published(string islandId,InspirationDefinition entry) =>
            flow.Office.HasReceipt(PublicationReceipt(islandId,entry.id));
        public bool PublishedAtHome(string id) => flow.Office.HasReceipt(PublicationReceipt(HomeIsland,id));
        public bool GameplayVisible => ready && !Modal && !photos.Busy && !localMap.panel.activeSelf && !(IslandWalkPlayer.Active && IslandWalkPlayer.Active.Paused);
        public bool Walking => walk.IsWalking;

        public ArrivalStationery Interface => view;
        bool Modal => HolidayOpen || (view && view.PresetsOpen) || showingAtlas || book.gameObject.activeSelf || view.Reporting;
        IEnumerable<InspirationDefinition> Pages()
        {
            foreach(var entry in flow.islandController.CurrentIsland?.inspirations ?? Array.Empty<InspirationDefinition>())
                if(entry && (Guide==null || Guide.AllowPage(entry)))yield return entry;
        }

        void Start()
        {
            Guide=guidance && guidance.isActiveAndEnabled ? guidance : null;
            build=flow.islandWorld.buildingEditor;
            buildScaler=build.panel.GetComponentInParent<UnityEngine.UI.CanvasScaler>(true);
            if(buildScaler)baseResolution=buildScaler.referenceResolution;
            var scope=flow.islandController.islandScope;
            photos=scope.inspirations.panel;
            view=Instantiate(interfacePrefab,transform,false);
            try
            {
                if(flow.Office==null)throw new InvalidOperationException(GameText.Get("IslandGameSession.Start.message"));
                Guide?.Initialize(this);
                BindHoliday();
            }
            catch(Exception e)
            {
                view.loadError.transform.parent.gameObject.SetActive(true);
                view.loadError.text=GameText.Get("IslandGameSession.Start")+e.Message;
                Debug.LogException(e,this);enabled=false;return;
            }
            view.Bind(AcceptLetter,ToggleBook,OpenBuild,EnterWalk,OpenMap,OpenAtlas,CollectIncome,CloseReport);
            var walkDrag = view.WalkButton.gameObject.AddComponent<WalkSpawnDrag>();
            walkDrag.Drop = point => { if (CanReturnToWalk && walk.TryEnterAt(point)) RefreshHud(); };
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

            localMap.CanOpen=()=>ready&&Expanded&&!Modal&&!photos.Busy&&!build.IsEditing;
            flow.EntryStarted += Departing;
            flow.VoyageStarted += HideForVoyage;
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
            view.titlePage.SetActive(false); holiday.port.title.SetActive(true);
            holiday.port.resume.interactable=flow.islands.Any(i=>i.owned);
            view.resumeButton.interactable=flow.islands.Any(i=>i.owned);
            view.chooseMapButton.interactable=true;
        }
        void ResumeIsland()
        {
            if(launching)return;
            var last=flow.Office.ArriveAtHome ? HomeIsland : flow.islandController.LastIslandId;
            int index=Array.FindIndex(flow.islands,i=>i.owned && i.definition.islandId==last);
            if(index<0)index=Array.FindIndex(flow.islands,i=>i.owned);
            if(index<0)return;
            view.resumeButton.interactable=view.chooseMapButton.interactable=false;
            Travel(index);
        }
        void ChooseMapFromTitle()
        {
            if(launching)return;
            view.titlePage.SetActive(false);holiday.port.title.SetActive(false);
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
            showInvite=false;view.Invite(false);DismissNotice();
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
            if(!item.owned && flow.Office.Wallet<item.price)return;
            launching=true;atlas.SetBusy();RefreshHud();flow.TravelTo(index);
        }
        void Leaving(){UnloadResort();LeaveShore();pendingPublication=null;ready=false;DismissNotice();view.Invite(false);view.ClosePresets();view.CloseReport();book.gameObject.SetActive(false);RefreshHud();}
        void Departing()
        {
            holiday.port.title.SetActive(false);
            PauseResort();
            launching = true;
            // Voyage.Prepare snapshots the editor pose, cursor and orbit state.
            // Release walk mode before that snapshot, not later on IslandClosed.
            if (walk.IsWalking) walk.Exit();
        }
        void HideForVoyage()
        {
            atlas.Hide();
            view.gameObject.SetActive(false);
        }
        void Entered(bool success)
        {
            view.gameObject.SetActive(true);
            launching=false;
            view.titlePage.SetActive(false);holiday.port.title.SetActive(false);
            if(!success){ready=false;showingAtlas=true;atlas.Open(true);atlas.ShowError(GameText.Get("IslandGameSession.Entered"));RefreshHud();return;}
            ready=true;showingAtlas=false;atlas.Hide();
            credited=-1;

            Guide?.Landfall();
            VisitShore();
            LandAtResort();
            // A photo may have been filed just before the game quit, before listeners received the event.
            var islandId=flow.islandController.CurrentIsland.islandId;
            foreach(var p in Pages())
                if(p.publicationIncome>0 && photos.IsCompleted(p.id) && !Published(islandId,p) && !TryPay(p,out _))break;
            Guide?.OfferExpansion();
            RefreshHud();
        }
        void Update()
        {
            DetailScale=Mathf.Clamp(lodDistanceScale,.25f,2f);
            if(!ready)
            {
                if(showingAtlas && !launching && Keyboard.current?.escapeKey.wasPressedThisFrame==true && !atlas.ClosePreview())CloseAtlas();
                return;
            }
            if(view==null)return;
            if(roaming){ShoreCommands();return;}
            if(TouchOverlay.Current is { } touch && walk.IsWalking && IslandWalkPlayer.Active is { } player &&
               !player.MenuOpen && !player.Paused && !Modal && !localMap.panel.activeSelf)
                player.PresentTouchControls(touch,resort!=null);
            if(resort!=null && walk.IsWalking && !photos.Busy && !Modal && (Keyboard.current?.xKey.wasPressedThisFrame==true ||
               TouchOverlay.Current?.Pressed(TouchAction.Return)==true)){walk.Exit();ResumeResort();return;}
            if(view.Reporting)view.UpdatePublication();
            Guide?.UpdateArrival();
            if(bannerUntil>0&&Time.unscaledTime>=bannerUntil){bannerUntil=0;DismissNotice();}
            if(showInvite&&Time.unscaledTime>=inviteUntil){showInvite=false;view.Invite(false);}
            bool paused=IslandWalkPlayer.Active&&IslandWalkPlayer.Active.Paused;
            if(paused!=walkPaused){walkPaused=paused;RefreshHud();}
            if(UpdateHoliday())return;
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
            var mouse=IslandPointer.current;
            if(mouse==null || launching || !CanReturnToWalk || !GameplayVisible ||
                (IslandPointer.OverUI))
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
            ScaleTouchCanvas();
            if (!view || !book) return;
            build.WorkshopFrame(!launching&&GameplayVisible);
            if(resort!=null && !roaming && !walk.IsWalking && !build.IsEditing && build.navigation.Current==IslandUINavigation.Section.Browse)ResumeResort();
            if(roaming){Port.field.SetActive(false);Port.bubble.SetActive(false);return;}
            PresentBeach();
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
            else if(keys[ArrivalStationery.AtlasKey].wasPressedThisFrame)OpenAtlas();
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
            view.Hud(!roaming&&open&&browseOrWalk,Building,CanReturnToWalk,Expanded,
                Guide!=null && Pages().Any(p=>Guide.Unread(p.id)),Guide?.NewTools ?? false,income);
            view.ShowPresetEntry(false);
            view.queue.gameObject.SetActive(false);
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
            DismissNotice();book.Open(Pages(),focus);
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
            var camera=walk.sceneCamera;
            bool fromShore=roaming;
            var position=camera.transform.position;
            var rotation=camera.transform.rotation;
            float fov=camera.fieldOfView;
            float near=camera.nearClipPlane;
            PauseResort();
            if(walk.IsWalking)walk.Exit();
            Guide?.BuildOpened();DismissNotice();
            build.BeginEditing();
            if(fromShore && build.IsEditing)
            {
                camera.fieldOfView=fov;
                camera.nearClipPlane=near;
                walk.orbitCamera.AdoptRoamingView(position,rotation,resort.Position);
            }
            RefreshHud();
        }
        void EnterWalk(){if(resort!=null)ResumeResort();else if(CanReturnToWalk)walk.Enter();RefreshHud();}
        void OpenMap(){if(ready&&Expanded&&!Modal&&!photos.Busy)localMap.Open();RefreshHud();}
        bool CanPhotograph(InspirationDefinition entry) => Guide == null || Guide.AllowPhotography(entry);
        void StartPhoto(InspirationDefinition entry)
        {
            if(!Pages().Contains(entry)||!CanPhotograph(entry))return;
            CloseBook();DismissNotice();
            if(!walk.IsWalking)walk.Enter();
            photos.BeginTask(entry, walk.Backpack);RefreshHud();
        }
        bool Pay(InspirationDefinition entry)
        {
            var islandId=flow.islandController.CurrentIsland.islandId;
            return entry.publicationIncome>0 && flow.Office.PublishOnce(islandId,PublicationReceipt(islandId,entry.id),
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
            Witness(Life.Experience.Photograph);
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
            Notify(GameText.Get("IslandGameSession.AnnounceExpansion"),GameText.Get("IslandGameSession.AnnounceExpansion.2"));RefreshHud();
        }
        void DismissNotice()
        {
            if(holiday && holiday.notice)holiday.notice.SetActive(false);
            bannerUntil=0;
        }
        public void Notify(string line,string title)
        {
            holiday.noticeTitle.text=title;
            holiday.noticeBody.text=line;
            holiday.notice.SetActive(true);
            bannerUntil=Time.unscaledTime+3.5f;
        }
        void OnDestroy()
        {
            DetailScale=1f;
            if(buildScaler)buildScaler.referenceResolution=baseResolution;
            UnbindHoliday();
            if(flow){flow.EntryStarted-=Departing;flow.VoyageStarted-=HideForVoyage;flow.EntryFinished-=Entered;if(flow.islandController)flow.islandController.IslandClosed-=Leaving;}
            if(photos){photos.Submitted-=Submitted;photos.EditRequested-=OpenBuild;}
            if(build && build.navigation)build.navigation.SectionChanged-=SectionChanged;
            if(localMap)localMap.CanOpen=null;
        }
    }
}
