using System;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static CoralBayNext.Director.ArrivalChapter;

[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace CoralBayNext.Director
{
    [DefaultExecutionOrder(250)]
    public sealed class ArrivalDirector : MonoBehaviour
    {
        const string HomeIsland="postmark";
        static readonly string[] openingPages={"first-cottage","parasol-sunset","sea-window"};
        ArrivalFlow flow;
        IslandBuildingEditor build;
        IslandWalkMode walk;
        IslandMapPanel localMap;
        InspirationPanel photos;
        ArrivalChapter chapter;
        InspirationDefinition[] postcards;
        ArrivalStationery view;
        InspirationBookView book;
        IslandChartView atlas;
        Button allIslands;
        readonly List<GameObject> replacedWalkButtons=new List<GameObject>();
        CanvasGroup browse;
        InspirationDefinition pendingPublication;
        bool ready, showingAtlas, showInvite, revealStarted, launching;
        bool walkPaused;
        float revealTime, bannerUntil, inviteUntil;
        bool Expanded { get; set; }
        bool Published(InspirationDefinition entry)=>flow.Economy.HasReceipt("postcard/"+entry.id);
        bool AtHome => flow.islandController.CurrentIsland && flow.islandController.CurrentIsland.islandId==HomeIsland;
        bool Followups { get; set; }
        void ReadUnlocks(){Followups=Published(postcards[0]);Expanded=Followups && Published(postcards[1]) && Published(postcards[2]);}
        bool Modal => showingAtlas || book.gameObject.activeSelf || view.Reporting;
        IEnumerable<InspirationDefinition> Pages()
        {
            yield return postcards[0];
            if(Followups){yield return postcards[1];yield return postcards[2];}
            if(Expanded)foreach(var task in photos.tasks)if(task)yield return task;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            ArrivalFlow.Configuring-=Configure;
            ArrivalFlow.Configuring+=Configure;
        }
        static void Configure(ArrivalFlow flow)
        {
            if(flow.gameObject.scene.name!="CoralBayNext_Arrival")return;
            IslandSaveSlot.Select("IslandCareer");
            flow.wallet=500000;flow.UseInitialOwnership=false;
            var host=new GameObject("Arrival Director");
            SceneManager.MoveGameObjectToScene(host,flow.gameObject.scene);
            host.AddComponent<ArrivalDirector>().flow=flow;
        }
        void Start()
        {
            build=flow.islandWorld.buildingEditor;
            var scope=flow.islandController.islandScope;
            photos=scope.inspirations.panel;
            walk=FindFirstObjectByType<IslandWalkMode>(FindObjectsInactive.Include);
            localMap=flow.islandPage.GetComponentInChildren<IslandMapPanel>(true);
            view=Instantiate(Resources.Load<ArrivalStationery>("ArrivalInterface"),transform,false);
            try
            {
                if(flow.Economy==null)throw new InvalidOperationException("经营存档读取失败");
                chapter=ArrivalChapter.Load();
                postcards=openingPages.Select(id=>Resources.Load<InspirationDefinition>("IslandPostcards/"+id)
                    ?? throw new InvalidOperationException("缺少灵感页 "+id)).ToArray();
            }
            catch(Exception e)
            {
                flow.homePage.SetActive(false);
                view.loadError.transform.parent.gameObject.SetActive(true);
                view.loadError.text="无法打开开篇存档\n"+e.Message;
                Debug.LogException(e,this);enabled=false;return;
            }
            ReadUnlocks();
            view.Bind(AcceptLetter,ToggleBook,OpenBuild,EnterWalk,OpenMap,OpenAtlas,CollectIncome,CloseReport);
            book=view.notebook;
            book.Bind(flow.islandController,CloseBook,StartPhoto,entry=>photos.IsCompleted(entry.id)||Published(entry));
            atlas=view.atlas;
            atlas.Bind(flow,Travel,CloseAtlas,()=>{CloseAtlas();OpenMap();},IslandUnlocked);
            allIslands=view.atlasTab;
            allIslands.onClick.AddListener(OpenAtlas);
            allIslands.gameObject.SetActive(false);
            browse=build.navigation.RootFor(IslandUINavigation.Section.Browse).AddComponent<CanvasGroup>();
            browse.alpha=0;browse.interactable=false;browse.blocksRaycasts=false;
            var walkRoot=build.navigation.RootFor(IslandUINavigation.Section.Walk);
            foreach(var button in walkRoot.GetComponentsInChildren<Button>(true))
            {
                bool replaced=button==photos.walkOpen;
                for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
                    replaced|=button.onClick.GetPersistentTarget(i)==localMap && button.onClick.GetPersistentMethodName(i)==nameof(IslandMapPanel.Open);
                if(replaced && button.gameObject.activeSelf){replacedWalkButtons.Add(button.gameObject);button.gameObject.SetActive(false);}
            }
            build.CatalogFilter=AllowItem;photos.BookRequested=ToggleBook;
            localMap.CanOpen=()=>ready&&Expanded&&!Modal&&!photos.Busy&&!build.IsEditing;
            flow.EntryFinished+=Entered;photos.Submitted+=Submitted;
            flow.islandController.IslandClosed+=Leaving;
            build.navigation.SectionChanged+=SectionChanged;
            flow.homePage.SetActive(false);
            if(flow.Economy.Owns(HomeIsland))
            {
                var last=flow.islandController.LastIslandId;
                int index=Array.FindIndex(flow.islands,i=>i.owned&&i.definition.islandId==last);
                if(index<0)index=Array.FindIndex(flow.islands,i=>i.definition.islandId==HomeIsland);
                OpenAtlas();Travel(index);
            }
            else if(chapter.step==Step.Letter)view.Letter(true);
            else OpenAtlas();
        }
        void AcceptLetter()
        {
            chapter.step=Step.ChoosingIsland;chapter.Save();
            view.Letter(false);OpenAtlas();
        }
        bool AllowItem(BuildingDefinition d) => Expanded || d.id=="starter-cottage" || d.id=="boardwalk" ||
            Followups && (d.id=="villa-window" || d.id=="sun-umbrella");
        bool IslandUnlocked(ArrivalFlow.Island item)=>Expanded||item.definition.islandId==HomeIsland;
        void OpenAtlas()
        {
            showInvite=false;view.Invite(false);view.HideBanner();
            if(ready && !Expanded)return;
            if(localMap.panel.activeSelf)localMap.Close();
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            showingAtlas=true;atlas.Open(ready);
            RefreshHud();
        }
        void CloseAtlas()
        {
            if(!ready||launching)return;
            showingAtlas=false;atlas.Hide();
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            RefreshHud();
        }
        void Travel(int index)
        {
            if(launching||index<0||index>=flow.islands.Length)return;
            var item=flow.islands[index];
            if(!IslandUnlocked(item))return;
            if(!item.owned && flow.Economy.Wallet<item.price)return;
            launching=true;atlas.SetBusy();flow.TravelTo(index);
        }
        void Leaving(){ready=false;revealStarted=false;view.HideBanner();view.Invite(false);view.CloseReport();book.gameObject.SetActive(false);RefreshHud();}
        void Entered(bool success)
        {
            launching=false;
            if(!success){ready=false;showingAtlas=true;atlas.Open(false);atlas.ShowError("靠岸失败，可以再次登岛");RefreshHud();return;}
            ready=true;showingAtlas=false;atlas.Hide();
            walk.Enter();
            if(chapter.step<=Step.Landfall)
            {
                chapter.step=Step.Landfall;chapter.Save();
                revealTime=Time.unscaledTime+2.6f;revealStarted=false;
            }
            // A photo may have been filed just before the game quit, before listeners received the event.
            if(AtHome)foreach(var p in postcards)
                if(photos.IsCompleted(p.id)&&!Published(p)&&!TryPay(p,out _))break;
            if(Expanded&&!chapter.expansionAnnounced)AnnounceExpansion();
            RefreshHud();
        }
        void Update()
        {
            if(!ready||view==null)return;
            if(view.Reporting)view.UpdatePublication();
            if(chapter.step==Step.Landfall && Time.unscaledTime>=revealTime)
            {
                if(!revealStarted)
                {
                    revealStarted=true;view.Banner("新的灵感",postcards[0].title);
                    revealTime=Time.unscaledTime+2.8f;
                }
                else
                {
                    view.HideBanner();chapter.step=Step.Notebook;chapter.Save();RefreshHud();
                }
            }
            if(bannerUntil>0&&Time.unscaledTime>=bannerUntil){bannerUntil=0;view.HideBanner();}
            if(showInvite&&Time.unscaledTime>=inviteUntil){showInvite=false;view.Invite(false);}
            bool paused=IslandWalkPlayer.Active&&IslandWalkPlayer.Active.Paused;
            if(paused!=walkPaused){walkPaused=paused;RefreshHud();}
            HandleShortcuts();
            // Photo review and cancellation can also be entered from the shutter keyboard shortcuts.
            if(photos.Busy!=lastPhotoBusy){lastPhotoBusy=photos.Busy;RefreshHud();}
            if(Expanded && Time.unscaledTime>=nextIncomeUpdate){nextIncomeUpdate=Time.unscaledTime+1;RefreshHud();}
        }
        float nextIncomeUpdate;
        bool lastPhotoBusy;
        void HandleShortcuts()
        {
            var keys=Keyboard.current;
            if(keys==null||launching)return;
            if(book.gameObject.activeSelf)
            {
                if(keys[ArrivalStationery.BookKey].wasPressedThisFrame||keys.escapeKey.wasPressedThisFrame)CloseBook();
                return;
            }
            if(showingAtlas||view.Reporting)
            {
                if(keys.escapeKey.wasPressedThisFrame){if(showingAtlas)CloseAtlas();else CloseReport();}
                return;
            }
            if(walkPaused||photos.Busy||build.IsEditing)return;
            if(localMap.panel.activeSelf)
            {
                if(keys[ArrivalStationery.MapKey].wasPressedThisFrame)localMap.Close();
                else if(keys[ArrivalStationery.AtlasKey].wasPressedThisFrame&&Expanded)OpenAtlas();
                return;
            }
            if(chapter.step<Step.Notebook)return;
            if(keys[ArrivalStationery.BookKey].wasPressedThisFrame)ToggleBook();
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
        void RefreshHud()
        {
            if(view==null||!allIslands)return;
            var section=build.navigation.Current;
            bool open=ready&&chapter.step>=Step.Notebook&&!walkPaused&&!Modal&&!photos.Busy;
            bool browseOrWalk=section==IslandUINavigation.Section.Browse||section==IslandUINavigation.Section.Walk;
            long income=ready?(long)flow.Economy.GetIsland(flow.islandController.CurrentIsland.islandId).Unclaimed:0;
            view.Hud(open&&browseOrWalk,chapter.step>=Step.Building,Followups&&!walk.IsWalking,Expanded,
                Pages().Any(p=>!chapter.readPages.Contains(p.id)),!chapter.openedTools,income);
            allIslands.gameObject.SetActive(open&&Expanded&&section==IslandUINavigation.Section.Map);
            view.Invite(open&&browseOrWalk&&showInvite);
        }
        void ToggleBook()
        {
            if(book.gameObject.activeSelf){CloseBook();return;}
            if(!ready||chapter.step<Step.Notebook||Modal||photos.Busy||build.IsEditing||localMap.panel.activeSelf)return;
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(true);
            view.HideBanner();book.Open(Pages());
            foreach(var p in Pages())if(!chapter.readPages.Contains(p.id))chapter.readPages.Add(p.id);
            chapter.Save();RefreshHud();
        }
        void CloseBook()
        {
            book.gameObject.SetActive(false);
            if(chapter.step==Step.Notebook)
            {
                chapter.step=Step.Building;chapter.Save();
                Notify("新的工具","可以搭建第一间水屋了");
            }
            if(IslandWalkPlayer.Active)IslandWalkPlayer.Active.SetMenuOpen(false);
            RefreshHud();
        }
        void OpenBuild()
        {
            if(!ready||chapter.step<Step.Building||Modal||photos.Busy)return;
            if(walk.IsWalking)walk.Exit();
            chapter.openedTools=true;chapter.Save();view.HideBanner();
            build.open.onClick.Invoke();build.OpenInventory();RefreshHud();
        }
        void EnterWalk(){if(ready&&Followups&&!Modal&&!photos.Busy)walk.Enter();RefreshHud();}
        void OpenMap(){if(ready&&Expanded&&!Modal&&!photos.Busy)localMap.Open();RefreshHud();}
        void StartPhoto(InspirationDefinition entry)
        {
            if(!Pages().Contains(entry))return;
            CloseBook();view.HideBanner();
            if(entry==postcards[2] || entry.detection==InspirationDefinition.Detection.SlideToSea)
                if(!walk.IsWalking)walk.Enter();
            photos.BeginTask(entry);RefreshHud();
        }
        bool Pay(InspirationDefinition entry)=>entry.publicationIncome>0&&flow.Economy.PublishOnce(flow.islandController.CurrentIsland.islandId,"postcard/"+entry.id,entry.publicationIncome,entry.publicationViews,entry.publicationBookings,DateTime.UtcNow);
        bool TryPay(InspirationDefinition entry,out bool paid)
        {
            paid=false;
            try { paid=Pay(entry);ReadUnlocks();pendingPublication=null;return true; }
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
            if(Expanded&&!chapter.expansionAnnounced)AnnounceExpansion();
            else if(Followups&&Pages().Any(p=>!chapter.readPages.Contains(p.id)))Notify("手记里多了两页","伞下的落日   ·   一扇海景窗");
            RefreshHud();
        }
        void AnnounceExpansion()
        {
            chapter.expansionAnnounced=true;chapter.Save();
            showInvite=true;inviteUntil=Time.unscaledTime+12;
            Notify("一封来自群岛的邀请","可以去挑下一座岛了");RefreshHud();
        }
        void Notify(string line,string title){view.Banner(line,title);bannerUntil=Time.unscaledTime+3.5f;}
        void OnDestroy()
        {
            if(flow){flow.EntryFinished-=Entered;if(flow.islandController)flow.islandController.IslandClosed-=Leaving;}
            if(photos){photos.BookRequested=null;photos.Submitted-=Submitted;}
            if(build){build.CatalogFilter=null;if(build.navigation)build.navigation.SectionChanged-=SectionChanged;}
            if(localMap)localMap.CanOpen=null;
            foreach(var button in replacedWalkButtons)if(button)button.SetActive(true);
            if(browse)Destroy(browse);
        }
    }
}
