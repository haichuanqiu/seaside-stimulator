using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    [DefaultExecutionOrder(400)]
    public sealed class ItemShowroom : MonoBehaviour
    {
        public string arrivalScene="PearlTide_Arrival";
        public string firstItem="climbing-bougainvillea";
        public Transform fixtures;
        public Material timber, wall, boards;
        public GameObject bar, directory;
        public Button previous,next,contents,reset,compare,edit,walk,back,lightSwitch;
        public Button sectionTemplate, entryTemplate;
        public ScrollRect scroll;
        public Text caption,counter;
        public Image icon;
        public ViewpointOverlay viewpoint;

        readonly List<GalleryEntry> all=new();
        readonly List<GalleryEntry> filtered=new();
        readonly List<Button> rows=new();
        ArrivalFlow flow;
        IslandBuildingEditor editor;
        IslandWalkMode player;
        ExhibitStage stage;
        int index;
        bool night, busy, ready, inside;
        string section;
        BuildingDefinition Current => filtered[index].Item;
        int refitFrame;
        GodViewMarker marker;
        IEnumerable<BuildingDefinition> Family => all.Where(entry=>!entry.IsDinnerPlan && entry.Form==WorkshopForm.Default).Select(entry=>entry.Item).Where(d=>d.itemType==Current.itemType && ExhibitStage.CanCompare(d));

        void Prepare(ArrivalFlow incoming)
        {
            if(incoming.gameObject.scene.name!=arrivalScene)return;
            flow=incoming;
            flow.saveSlot="ItemShowroom";
            var session=flow.GetComponentInParent<IslandGameSession>() ?? FindFirstObjectByType<IslandGameSession>();
            session.enabled=false;
            player=session.walk;
            editor=flow.islandWorld.buildingEditor;
            editor.TransientLayout=true;
        }

        async void Start()
        {
            try
            {
                foreach(var label in GetComponentsInChildren<Text>(true))label.font=IslandUIFont.Display;
                caption.text="正在布置展厅";
                ArrivalFlow.Initializing+=Prepare;
                try { await SceneManager.LoadSceneAsync(arrivalScene,LoadSceneMode.Additive); }
                finally { ArrivalFlow.Initializing-=Prepare; }
                if(!this)return;
                if(!flow)throw new InvalidOperationException("请保留 PearlTide_Arrival 场景");
                SceneManager.SetActiveScene(flow.gameObject.scene);
                var session=FindFirstObjectByType<IslandGameSession>(FindObjectsInactive.Include);
                var port=session.Port;
                foreach(var obj in new[]{port.title,port.field,port.bubble,port.tray,port.journal,port.nursery,
                    session.holiday.book,session.holiday.badge.gameObject,session.holiday.grid.gameObject}) if(obj)obj.SetActive(false);
                player.AllowVisitors=()=>false;
                editor.BindWorkshop(port,Return);
                await flow.islandController.OpenAsync(flow.catalog.startingIsland,()=>flow.islandPage.SetActive(true));
                if(!this)return;
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                player.orbitCamera.enabled=true;
                SetLighting();
                stage=new ExhibitStage(editor,fixtures,timber,wall,boards);
                foreach(var item in editor.Presets.OrderBy(ExhibitStage.Section).ThenBy(d=>d.itemType).ThenBy(d=>d.id))
                {
                    all.Add(new GalleryEntry(item));
                    // Include editable forms that share an asset with a basic item.
                    if(item.id=="restaurant-table")all.Add(new GalleryEntry(item,true));
                    if(item.id==SunkenTerrace.DeckId)
                        foreach(var form in WorkshopForms.Courts)all.Add(new GalleryEntry(item,form:form));
                    if(item.id=="water-slide")
                        foreach(var form in WorkshopForms.Slides)all.Add(new GalleryEntry(item,form:form));
                }
                if(all.Count==0)throw new InvalidOperationException("未找到物品目录");
                Bind();
                ready=true;
                Filter("全部",firstItem);
            }
            catch(OperationCanceledException) when(!this || !isActiveAndEnabled) {}
            catch(Exception e){caption.text="展厅启动失败";Debug.LogException(e,this);}
        }

        void OnDestroy() => ArrivalFlow.Initializing-=Prepare;
        void Bind()
        {
            previous.onClick.AddListener(()=>Move(-1));
            next.onClick.AddListener(()=>Move(1));
            contents.onClick.AddListener(()=>{
                directory.SetActive(!directory.activeSelf);
                if(directory.activeSelf)RevealSelection();
            });
            reset.onClick.AddListener(()=>{
                if(stage.IsVine)stage.ClearPlant();
                else Show(index);
            });
            compare.onClick.AddListener(()=>Show(index,!stage.IsGroup));
            edit.onClick.AddListener(Edit);
            walk.onClick.AddListener(Walk);
            back.onClick.AddListener(Return);
            lightSwitch.onClick.AddListener(()=>{night=!night;SetLighting();});
            foreach(var name in new[]{"全部"}.Concat(all.Select(entry=>ExhibitStage.Section(entry.Item)).Distinct()))
            {
                var button=Instantiate(sectionTemplate,sectionTemplate.transform.parent);
                button.name=name;
                button.GetComponentInChildren<Text>().text=name;
                button.onClick.AddListener(()=>Filter(name,null));
                button.gameObject.SetActive(true);
            }
        }

        void SetLighting()
        {
            var sun=flow.islandController.DayNight;
            sun?.SetHour(night?20:10);
            sun?.SetPaused(true);
            lightSwitch.GetComponentInChildren<Text>().text=night?"白天":"夜景";
        }

        void Filter(string name,string initial)
        {
            section=name;
            filtered.Clear();
            filtered.AddRange(all.Where(d=>name=="全部" || ExhibitStage.Section(d.Item)==name));
            foreach(Transform row in sectionTemplate.transform.parent)
                if(row.gameObject.activeSelf)row.GetComponent<Image>().color=row.name==name?IslandPaper.Gold:IslandPaper.Row;
            for(int i=0;i<Math.Max(filtered.Count,rows.Count);i++)
            {
                if(i==rows.Count)
                {
                    int slot=i;
                    var button=Instantiate(entryTemplate,scroll.content);
                    button.onClick.AddListener(()=>{directory.SetActive(false);Show(slot);});
                    rows.Add(button);
                }
                rows[i].gameObject.SetActive(i<filtered.Count);
                if(i>=filtered.Count)continue;
                var item=filtered[i];
                rows[i].GetComponentInChildren<Text>().text=Label(item);
                var image=rows[i].transform.GetChild(0).GetComponent<Image>();
                image.sprite=item.Item.icon;
                image.enabled=item.Item.icon;
            }
            scroll.StopMovement();
            scroll.verticalNormalizedPosition=1;
            Show(Math.Max(0,filtered.FindIndex(d=>d.Item.id==initial)));
        }

        static string Label(GalleryEntry entry) => entry.IsDinnerPlan ? "海风晚餐" :
            WorkshopForms.Label(entry.Form) ?? (string.IsNullOrWhiteSpace(entry.Item.displayName)?entry.Item.id:entry.Item.displayName);
        void RevealSelection()
        {
            Canvas.ForceUpdateCanvases();
            var viewport=scroll.viewport.rect.height;
            float range=scroll.content.rect.height-viewport;
            float center=-((RectTransform)rows[index].transform).anchoredPosition.y;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition=range<=0?1:1-Mathf.Clamp01((center-viewport*.5f)/range);
        }

        void Move(int step)
        {
            directory.SetActive(false);
            Show((index+step+filtered.Count)%filtered.Count);
        }
        void Show(int slot,bool group=false)
        {
            if(!ready || busy || inside)return;
            refitFrame=-1;
            if(group)directory.SetActive(false);
            busy=true;
            rows[index].image.color=IslandPaper.Paper;
            index=slot;
            rows[index].image.color=IslandPaper.Gold;
            var item=Current;
            var list=group?Family.ToList():new List<BuildingDefinition>{item};
            caption.text=Label(filtered[index])+(group?"  × "+list.Count:"");
            counter.text=section+"    "+(index+1)+" / "+filtered.Count;
            icon.sprite=item.icon;
            icon.enabled=item.icon;
            compare.interactable=ExhibitStage.CanCompare(item) && Family.Skip(1).Any();
            compare.GetComponentInChildren<Text>().text=group?"单件":"同类对照";
            edit.interactable=walk.interactable=false;
            try
            {
                stage.Show(list,filtered[index]);
                marker=stage.Marker;
                refitFrame=item is HouseBlockDefinition or HouseDefinition ? Time.frameCount+2 : -1;
                Frame();
                edit.interactable=!marker;
                walk.interactable=true;
                edit.GetComponentInChildren<Text>().text=stage.IsVine?"施肥 / 修剪":"编辑";
            }
            catch(Exception e)
            {
                counter.text=item.id+"  ·  生成失败";
                Debug.LogException(e,this);
            }
            finally {busy=false;}
        }

        void Frame()
        {
            stage.Reframe();
            float covered=0;
            if(inside && editor.IsEditing && editor.portUI)
            {
                RectTransform dock=null;
                if(Current is HouseBlockDefinition &&
                    editor.GetComponent<HouseBuildingHandler>().UI is HouseEditorUI house && house.houseTools)
                    dock=(RectTransform)house.houseTools.transform;
                else if(editor.ordinaryProperties.CanReshape)
                    dock=editor.portUI.toolDock;
                if(dock)covered=Mathf.Clamp(dock.TransformPoint(dock.rect.max).x/Screen.width,0,.4f);
            }
            float elevation=stage.IsCourt?57:stage.IsGroup?40:stage.IsVine?12:
                Current.itemType=="floating-flower"?56:Current.id=="soaking-tub"?37:23;
            player.orbitCamera.FrameExhibit(stage.Bounds,stage.IsVine?-12:-28,elevation,covered);
        }
        void Edit()
        {
            if(!stage.HasSubject)return;
            Switch(true);
            editor.BeginEditing();
            editor.SelectNode(stage.Primary);
            if(Current is HouseBlockDefinition &&
                editor.GetComponent<HouseBuildingHandler>().UI is HouseEditorUI house)
                house.BeginBuildingMode();
            Frame();
        }
        void Walk()
        {
            Switch(true);
            stage.Reframe();
            player.VisitAt(stage.Spawn,stage.Approach(IslandWalkPlayer.PreferredThirdPerson));
        }
        void Switch(bool entering)
        {
            inside=entering;
            directory.SetActive(false);
            bar.SetActive(!entering);
            back.gameObject.SetActive(entering);
        }
        void Return()
        {
            if(!inside)return;
            if(player.IsWalking)player.Exit();
            if(editor.IsEditing)
            {
                if(editor.VinesFeature.Active)editor.VinesFeature.EndVineTool();
                editor.FinishEditing();
            }
            Switch(false);
            if(!stage.HasSubject)Show(index);
            else Frame();
        }
        void Update()
        {
            if(!ready)return;
            var key=Keyboard.current;
            if(inside)
            {
                if((!editor.IsEditing && !player.IsWalking) || (key?.tabKey.wasPressedThisFrame==true &&
                    !IslandBuildingEditor.HasFocusedInput())) Return();
                return;
            }
            if(key==null)return;
            if(key.escapeKey.wasPressedThisFrame)directory.SetActive(false);
            if(key.leftArrowKey.wasPressedThisFrame)Move(-1);
            if(key.rightArrowKey.wasPressedThisFrame)Move(1);
            if(key.homeKey.wasPressedThisFrame && stage.HasSubject)Frame();
        }

        void LateUpdate()
        {
            if(!ready)return;
            if(Time.frameCount==refitFrame && !inside && stage.HasSubject)Frame();
            editor.WorkshopFrame(editor.IsEditing);
            if(marker)marker.Present(!inside,viewpoint,transform,player.sceneCamera,_=>Walk());
        }
    }
}
