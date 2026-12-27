using PearlTide.Life;
using System.IO;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    [DefaultExecutionOrder(250)]
    public sealed class IslandGameSession : MonoBehaviour
    {
        IslandGameSessionCultivationController _cultivationFeature;
        internal IslandGameSessionCultivationController CultivationFeature => _cultivationFeature ??= new IslandGameSessionCultivationController(this);
        IslandGameSessionHolidayController _holidayFeature;
        internal IslandGameSessionHolidayController HolidayFeature => _holidayFeature ??= new IslandGameSessionHolidayController(this);
        IslandGameSessionResortController _resortFeature;
        internal IslandGameSessionResortController ResortFeature => _resortFeature ??= new IslandGameSessionResortController(this);
        IslandGameSessionShoreController _shoreFeature;
        internal IslandGameSessionShoreController ShoreFeature => _shoreFeature ??= new IslandGameSessionShoreController(this);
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
        internal bool TouchBuilding => ready && !roaming && Editing && GameplayVisible;
        internal bool OrbitOnDrag(Vector2 pixel) => TouchBuilding && build.FreeCameraDrag(pixel);
        internal bool TouchEnabled => isActiveAndEnabled && (controls == ControlMode.Mobile || PearlWebProfile.LowMemory);
        float EffectiveDetailScale => Mathf.Clamp(lodDistanceScale, .25f, PearlWebProfile.LowMemory ? .55f : 2f);
        void Awake()
        {
            DetailScale=EffectiveDetailScale;
            gameObject.AddComponent<IslandTouchInput>().Bind(this);
        }

        public string HomeIsland => flow.catalog.startingIsland.islandId;
        [SerializeField] internal ArrivalFlow flow;
        [SerializeField] ArrivalStationery interfacePrefab;
        [SerializeField] ArrivalGuidance guidance;
        ArrivalGuidance Guide { get; set; }
        bool Notebook => Guide?.NotebookAvailable ?? true;
        internal IslandUINavigation Navigation { get; private set; }
        internal bool Editing => build && build.IsEditing;
        internal bool Building => build && (Guide?.BuildingAvailable ?? true) &&
            (!flow.islandWorld.CurrentIsland || !flow.islandWorld.CurrentIsland.bakedBuildings);
        bool Expanded => Guide?.ExpansionAvailable ?? true;

        internal IslandBuildingEditor build;
        UnityEngine.UI.CanvasScaler buildScaler;
        Vector2 baseResolution;

        void ScaleTouchCanvas()
        {
            if(!buildScaler || Screen.height<=0)return;
            var resolution=baseResolution;
            if(TouchEnabled && Editing)
            {
                // Preserve the complete ten-item strip and enough height for the inspector.
                float match=buildScaler.matchWidthOrHeight;
                float scale=Mathf.Pow(Screen.width/baseResolution.x,1-match)*Mathf.Pow(Screen.height/baseResolution.y,match);
                float limit=Mathf.Min(Screen.width/1580f,Screen.height/730f);
                resolution/=Mathf.Min(1.17f,limit/scale);
            }
            if(buildScaler.referenceResolution!=resolution)buildScaler.referenceResolution=resolution;
        }
        [SerializeField] internal IslandWalkMode walk;
        [SerializeField] internal IslandMapPanel localMap;
        internal InspirationPanel photos;
        ArrivalStationery view;
        InspirationBookView book;
        Action<InspirationDefinition> openMarkerPage;
        public InspirationBookView NotebookView => book;
        public InspirationPanel CapturePanel => photos;
        public InspirationDefinition CurrentPage(string id) => Pages().FirstOrDefault(entry=>entry.id==id);
        IslandChartView atlas;
        internal ConstructionListPanel construction;
        InspirationDefinition pendingPublication;
        internal bool ready, showingAtlas, showInvite, launching;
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
        internal bool Modal => HolidayOpen || (view && view.PresetsOpen) || showingAtlas || book.gameObject.activeSelf || view.Reporting;
        internal IEnumerable<ShorePicture> CompletedPictures()
        {
            foreach(var entry in Pages())
                if(photos.IsCompleted(entry.id) && entry.publicationIncome>0)
                    yield return new ShorePicture(entry.id,entry.title,()=>photos.LoadPhotograph(entry.id));
        }
        IEnumerable<InspirationDefinition> Pages()
        {
            foreach(var entry in flow.islandController.CurrentIsland?.inspirations ?? Array.Empty<InspirationDefinition>())
                if(entry && (Guide==null || Guide.AllowPage(entry)))yield return entry;
        }

        void Start()
        {
            Guide=guidance && guidance.isActiveAndEnabled ? guidance : null;
            build=flow.islandWorld.buildingEditor;
            if (build) buildScaler=build.panel.GetComponentInParent<UnityEngine.UI.CanvasScaler>(true);
            if(buildScaler)baseResolution=buildScaler.referenceResolution;
            var scope=flow.islandController.islandScope;
            Navigation=scope.Navigation;
            photos=scope.inspirations.panel;
            view=Instantiate(interfacePrefab,transform,false);
            try
            {
                if(Guide || !Port.creativeMode)flow.OpenProfile();
                Guide?.Initialize(this);
                HolidayFeature.BindHoliday();
            }
            catch(Exception e)
            {
                view.loadError.transform.parent.gameObject.SetActive(true);
                view.loadError.text=GameText.Get("IslandGameSession.Start")+e.Message;
                Debug.LogException(e,this);enabled=false;return;
            }
            view.Bind(AcceptLetter,ToggleBook,OpenBuild,EnterWalk,OpenMap,OpenAtlas,CollectIncome,CloseReport);
            var walkDrag = view.WalkButton.gameObject.AddComponent<WalkSpawnDrag>();
            walkDrag.Drop = point => { if (CanReturnToWalk && !flow.islandWorld.CurrentIsland.bakedBuildings && walk.TryEnterAt(point)) RefreshHud(); };
            view.BindPresets(() => OpenPresets(false), ClosePresets);
            book=view.notebook;
            book.Bind(CloseBook,StartPhoto,entry=>photos.IsCompleted(entry.id),CanPhotograph,photos.LoadPhotograph);
            openMarkerPage = OpenBook;
            atlas=view.atlas;
            atlas.Bind(flow,Travel,CloseAtlas,IslandUnlocked);
            view.localTab.onClick.AddListener(SwitchToLocalMap);
            view.atlasTab.onClick.AddListener(OpenAtlas);
            view.ShowMapTabs(false,false);
            construction=Navigation.RootFor(IslandUINavigation.Section.Browse).GetComponentInChildren<ConstructionListPanel>(true);
            view.queue.onClick.AddListener(ToggleConstruction);

            localMap.CanOpen=()=>ready&&Expanded&&!Modal&&!photos.Busy&&!Editing;
            flow.EntryStarted += Departing;
            flow.VoyageStarted += HideForVoyage;
            flow.EntryFinished+=Entered;photos.Submitted+=Submitted;
            photos.EditRequested+=OpenBuild;
            flow.islandController.IslandClosed+=Leaving;
            Navigation.SectionChanged+=SectionChanged;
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
            holiday.port.resume.interactable=view.resumeButton.interactable=true;
            view.chooseMapButton.interactable=true;
        }
        bool PrepareDeparture()
        {
            if(launching || flow.IsEntering)return false;
            try { flow.OpenProfile(); return true; }
            catch(Exception error)
            {
                Debug.LogException(error,this);
                view.loadError.transform.parent.gameObject.SetActive(true);
                view.loadError.text=flow.ModeName+"存档加载失败，请检查存档。";
                return false;
            }
        }
        internal void ResumeIsland()
        {
            if(!PrepareDeparture())return;
            var last=flow.Office.ArriveAtHome ? HomeIsland : flow.islandController.LastIslandId;
            int index=Array.FindIndex(flow.islands,i=>i.owned && i.definition.islandId==last);
            if(index<0)index=Array.FindIndex(flow.islands,i=>i.owned);
            if(index<0)return;
            view.resumeButton.interactable=view.chooseMapButton.interactable=false;
            Travel(index);
        }
        internal void ChooseMapFromTitle()
        {
            if(!PrepareDeparture())return;
            view.titlePage.SetActive(false);holiday.port.title.SetActive(false);
            OpenAtlas();
        }
        void AcceptLetter()
        {
            Guide?.AcceptLetter();
            view.Letter(false);OpenAtlas();
        }
        bool IslandUnlocked(ArrivalFlow.Island item) => item.owned || Guide==null || Guide.AllowIsland(item.definition);
        internal void ToggleConstruction()
        {
            if (ready && Building && construction && !Modal && !photos.Busy && Navigation.Current == IslandUINavigation.Section.Browse)
                construction.Toggle();
        }
        internal void OpenAtlas()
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
        void Leaving(){ResortFeature.UnloadResort();HolidayFeature.LeaveShore();pendingPublication=null;ready=false;DismissNotice();view.Invite(false);view.ClosePresets();view.CloseReport();book.gameObject.SetActive(false);RefreshHud();}
        void Departing()
        {
            holiday.port.title.SetActive(false);
            ResortFeature.PauseResort();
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
            HolidayFeature.VisitShore();
            ResortFeature.LandAtResort();
            // A photo may have been filed just before the game quit, before listeners received the event.
            var islandId=flow.islandController.CurrentIsland.islandId;
            foreach(var p in Pages())
                if(p.publicationIncome>0 && photos.IsCompleted(p.id) && !Published(islandId,p) && !TryPay(p,out _))break;
            Guide?.OfferExpansion();
            RefreshHud();
        }
        void Update()
        {
            DetailScale=EffectiveDetailScale;
            if(!ready)
            {
                if(showingAtlas && !launching && Keyboard.current?.escapeKey.wasPressedThisFrame==true && !atlas.ClosePreview())CloseAtlas();
                return;
            }
            if(view==null)return;
            if(roaming){ResortFeature.ShoreCommands();return;}
            if(TouchOverlay.Current is { } touch && walk.IsWalking && IslandWalkPlayer.Active is { } player &&
               !player.MenuOpen && !player.Paused && !Modal && !localMap.panel.activeSelf)
                player.PresentTouchControls(touch,resort!=null);
            if(resort!=null && walk.IsWalking && !photos.Busy && !Modal && (Keyboard.current?.xKey.wasPressedThisFrame==true ||
               TouchOverlay.Current?.Pressed(TouchAction.Return)==true)){walk.Exit();ResortFeature.ResumeResort();return;}
            if(view.Reporting)view.UpdatePublication();
            Guide?.UpdateArrival();
            if(bannerUntil>0&&Time.unscaledTime>=bannerUntil){bannerUntil=0;DismissNotice();}
            if(showInvite&&Time.unscaledTime>=inviteUntil){showInvite=false;view.Invite(false);}
            bool paused=IslandWalkPlayer.Active&&IslandWalkPlayer.Active.Paused;
            if(paused!=walkPaused){walkPaused=paused;RefreshHud();}
            if(HolidayFeature.UpdateHoliday())return;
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
            if(mouse==null || launching || !CanReturnToWalk || flow.islandWorld.CurrentIsland.bakedBuildings || !GameplayVisible ||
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
            if(Editing)build.SelectNode(id);
        }
        void LateUpdate()
        {
            ScaleTouchCanvas();
            if (!view || !book) return;
            if (build) build.WorkshopFrame(!launching&&GameplayVisible);
            if(resort!=null && !roaming && !walk.IsWalking && !Editing && Navigation.Current==IslandUINavigation.Section.Browse)ResortFeature.ResumeResort();
            if(roaming){Port.field.SetActive(false);Port.bubble.SetActive(false);return;}
            ShoreFeature.PresentBeach();
            bool browse = !launching && GameplayVisible && Notebook && Navigation.Current == IslandUINavigation.Section.Browse;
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
            if(walkPaused||photos.Busy||Editing)return;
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
        internal bool CanReturnToWalk => ready && (Building || (flow.islandWorld.CurrentIsland && flow.islandWorld.CurrentIsland.bakedBuildings)) && !walk.IsWalking &&
            Navigation.Current==IslandUINavigation.Section.Browse && !Modal && !photos.Busy;
        public void RefreshHud()
        {
            if(!atlas)return;
            var section=Navigation.Current;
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
            if (!ready || !Building || !Expanded || Modal || photos.Busy || Editing || localMap.panel.activeSelf) return false;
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
        internal void ToggleBook()
        {
            if(book.gameObject.activeSelf){CloseBook();return;}
            OpenBook(null);
        }
        void OpenBook(InspirationDefinition focus)
        {
            if(!ready||!Notebook||Modal||photos.Busy||Editing||localMap.panel.activeSelf)return;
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
        internal void OpenBuild()
        {
            if(!ready||!Building||Modal||photos.Busy)return;
            var camera=walk.sceneCamera;
            bool fromShore=roaming;
            var position=camera.transform.position;
            var rotation=camera.transform.rotation;
            float fov=camera.fieldOfView;
            float near=camera.nearClipPlane;
            ResortFeature.PauseResort();
            if(walk.IsWalking)walk.Exit();
            Guide?.BuildOpened();DismissNotice();
            build.BeginEditing();
            if(fromShore && Editing)
            {
                camera.fieldOfView=fov;
                camera.nearClipPlane=near;
                walk.orbitCamera.AdoptRoamingView(position,rotation,resort.Position);
            }
            RefreshHud();
        }
        internal void EnterWalk(){if(resort!=null)ResortFeature.ResumeResort();else if(CanReturnToWalk)walk.Enter();RefreshHud();}
        internal void OpenMap(){if(ready&&Expanded&&!Modal&&!photos.Busy)localMap.Open();RefreshHud();}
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
            HolidayFeature.Witness(Life.Experience.Photograph);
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
        internal void DismissNotice()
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
            HolidayFeature.UnbindHoliday();
            if(flow){flow.EntryStarted-=Departing;flow.VoyageStarted-=HideForVoyage;flow.EntryFinished-=Entered;if(flow.islandController)flow.islandController.IslandClosed-=Leaving;}
            if(photos){photos.Submitted-=Submitted;photos.EditRequested-=OpenBuild;}
            if(Navigation)Navigation.SectionChanged-=SectionChanged;
            if(localMap)localMap.CanOpen=null;
        }
        internal int mother=-1,father=-1,result=-1,gardenWait;
        internal readonly Transform[] sprigs=new Transform[8];
        [SerializeField] internal HolidayView holiday;
        internal IslandLife Office => flow.Office;
        internal string port;
        internal float nextTick, saveAt;
        internal bool HolidayOpen => holiday && holiday.book.activeSelf;
        internal IslandWalkPlayer host;
        internal static readonly string[] Ports = {"postmark","blue-bay","crescent","firefly-cove"};
        internal static readonly string[] ReefNames = {"绯枝珊瑚","碧冠珊瑚","金阶珊瑚","夜卷珊瑚","潮林珊瑚","玫瑰珊瑚","迷宫珊瑚","金鹿角珊瑚","紫瀑珊瑚","桃花珊瑚"};
        internal static readonly string[] Wishes={"寻找浅滩的绯色","海风里的双人晚餐","给家里寄张照片","从滑梯跃入大海","一汪小小的水"};
        internal static readonly string[] Ideas={
            "「能替我找一枝这座岛的珊瑚吗？」\n\n朝标记游去，在珊瑚旁按住 R 采苗。\n想帮它长快一些？再按住 R 刷掉藻膜。",
            "「听着海浪吃饭，会是什么味道？」\n\n用蓝图在平坦沙滩放一桌两椅。保存后，\n靠近任一餐椅按 F 坐下，邀请客人同桌。\n也可以用自己摆好的对座餐桌。",
            "「想把这座小岛装进信封里。」\n\n翻开摄影手记，按线索取景，\n拍到满意的画面后发表照片。",
            "「想在入海前，先兜一个大弯！」\n\n建造里选择水滑梯，调整末端对向海面。\n保存后走到顶端，亲自滑一趟。",
            "「我想在树影下游一会儿。」\n\n改造时选中泳池，试试「改成浅塘」。\n想要更自由的岸线，可以继续拖动轮廓点。\n回到漫游，在泳池里游起来就好。"};
        internal static string Clock(float time) => TimeSpan.FromSeconds(Mathf.CeilToInt(Mathf.Max(0,time))).ToString(@"mm\:ss");
        internal int Species => Mathf.Max(0,Array.IndexOf(Ports,port));
        void OnApplicationPause(bool pause){if(pause&&!string.IsNullOrEmpty(port))Office.Flush();}
        internal IShoreLife resort;
        internal bool roaming;
        internal int credited=-1;
        internal bool tucked, tracking;
        internal GameObject nursery;
        internal int selectedReef;
        internal Vector3 reef;
        internal readonly Transform[] corals=new Transform[4];
        internal readonly Renderer[] bloom=new Renderer[3];
        internal PortView Port=>holiday.port;
    }
}
