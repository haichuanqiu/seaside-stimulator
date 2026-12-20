using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CoralBayNext.Model;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.Linq;
using CoralBayNext.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandBuildingEditor
    {
        internal bool HandbookOpen => bookScope != null && inventoryPanel.activeSelf;
        CurvePathTool.SelectionBookmark returnPath;
        string returnStructure;

        Button handbook, sections, recentPage, options, returnFromDetail;
        bool optionsOpen, indexOpen;
        struct BookPage
        {
            public string category, query, item;
            public bool index, recent;
            public float scroll;
        }
        readonly Dictionary<string,BookPage> bookmarks = new();
        readonly Dictionary<string,List<BookPage>> bookTrails = new();
        List<BookPage> trail = new();
        string bookScope, returnSelection, placementBookScope, bookmarkedItem;
        bool resumeAfterCancel;
        internal bool PointerInsideHandbook(Vector2 pointer)
        {
            if (!inventoryPanel.activeInHierarchy) return false;
            var canvas = inventoryPanel.GetComponentInParent<Canvas>().rootCanvas;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)inventoryPanel.transform,
                pointer,canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
        }
        Button previous, continuousRail, freeRail;
        readonly List<HandbookShortcut> footerCategories = new();
        List<HandbookShortcut> visibleCategories;

        IEnumerable<string> ShortcutTags(BuildingNode node, HouseFloorNode floor)
        {
            var doc = Session.Document;
            IEnumerable<BuildingNode> selection = new[] { node };
            if (node is GroupNode)
                selection = selection.Concat(doc.SubtreeIds(node.id).Where(id => id != node.id)
                    .OrderBy(id => id,System.StringComparer.Ordinal).Select(doc.Require));
            foreach (var member in selection)
            {
                var tags = member is GroupNode group ? group.shortcutTags : DefinitionForNode(member)?.shortcutTags;
                if (tags != null)
                    foreach (var tag in tags) yield return tag;
                if (member is HouseFloorNode level) yield return level.index >= 0 ? "interior" : "terrace";
            }
        }

        readonly Dictionary<int,HashSet<string>> shortcutSections = new();
        int indexedCatalogVersion = -1;
        HashSet<string> AvailableShortcutSections(HouseFloorNode floor)
        {

            HashSet<string> Collect() => new HashSet<string>(BookDefinitions(floor)
                .SelectMany(definition => definition.tags ?? System.Array.Empty<string>()));

            if (indexedCatalogVersion != catalog.Version)
            {
                shortcutSections.Clear();
                indexedCatalogVersion = catalog.Version;
            }
            int scope = floor == null ? 0 : floor.index >= 0 ? 1 : 2;
            if (!shortcutSections.TryGetValue(scope,out var tags)) shortcutSections.Add(scope,tags = Collect());
            return tags;
        }

        internal int PresentCategories(BuildingNode node, HouseFloorNode floor, List<HandbookShortcut> buttons,
            Transform parent, System.Action<string> open)
        {
            var available = AvailableShortcutSections(floor);
            var tags = ShortcutTags(node,floor);
            string fallback = node == null ? "architecture" : floor != null && floor.index >= 0 ? "interior" : "terrace";
            var categories = categorySidebar.Shortcuts(tags,available).ToList();
            if (categories.Count == 0 && areaIndoors) categories.AddRange(categorySidebar.Shortcuts(new[] { "interior" },available));
            if (categories.Count == 0) categories.AddRange(categorySidebar.Shortcuts(new[] { fallback },available));
            if (categories.Count == 0 && categorySidebar.FirstAvailable(available,"buildings-and-platforms") is string first)
                categories.Add(first);
            for (int i = 0; i < categories.Count; i++)
            {
                if (i == buttons.Count) buttons.Add(categorySidebar.AddShortcut(parent,i,open));
                var tag = categories[i];
                buttons[i].Show(tag,categorySidebar.Caption(tag),categorySidebar.Icon(tag));
            }
            for (int i = categories.Count; i < buttons.Count; i++) buttons[i].gameObject.SetActive(false);
            visibleCategories = buttons;
            return categories.Count;
        }

        internal void OpenCategoryShortcut(string tag, BuildingNode structure = null)
        {
            if (!HandbookOpen && structure != null && GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI house && house.BuildingMode)
            {
                StartBook(StructureBookFloor(structure)?.id);
                returnStructure = structure.id;
                house.EndBuildingMode();
            }
            OpenPage(tag);
        }

        internal HouseFloorNode StructureBookFloor(BuildingNode structure) =>
            HousePlacement.StructureBookFloor(Session.Document,structure);

        BookPage CurrentPage() => new BookPage { category=inventoryCategory, query=inventorySearch.text,
            index=indexOpen, recent=recentCatalog, item=bookmarkedItem, scroll=inventoryScroll.verticalNormalizedPosition };

        void RememberBook()
        {
            if (bookScope != null && inventoryPanel.activeSelf) bookmarks[bookScope] = CurrentPage();
        }

        void StartBook(string scope)
        {
            returnSelection = SelectedId;
            var path = ActiveCurve?.Tool;
            returnPath = path && path.CanUsePathActions ? new CurvePathTool.SelectionBookmark(path) : default;
            returnStructure = null;
            bookScope = scope ?? "";
            if (!bookTrails.TryGetValue(bookScope,out trail)) bookTrails[bookScope]=trail=new List<BookPage>();
        }

        void ReadPage(BookPage page)
        {
            var scope = bookScope;
            var selection = returnSelection;
            CloseInventoryPanels();
            placing = false;
            ClearSelectionHandles();
            bookmarkedItem=page.item;
            var parent = Session.Document.Find(scope);
            SelectedId = parent?.id;
            if (parent != null) OpenScopedInventory(parent,page.category,page.recent);
            else
            {
                inventoryCategory = page.category;
                recentCatalog = page.recent;
                ShowInventoryChoices(d => page.recent || page.category == null || d.HasTag(page.category),
                    d=>BeginPlacement(d.id),page.recent ? recentItems.Select(catalog.FindDefinition).Where(d=>d) : null,true);
                inventoryPanel.SetActive(true);
            }
            bookScope = scope;
            returnSelection = selection;
            indexOpen = page.index;
            if (!string.IsNullOrEmpty(page.query))
            {
                inventorySearch.SetTextWithoutNotify(page.query);
                PopulateInventory();
            }
            Refresh();
            Canvas.ForceUpdateCanvases();
            inventoryScroll.StopMovement();
            inventoryScroll.verticalNormalizedPosition = page.scroll;
        }

        void OpenPage(string tag=null,bool index=false,bool recent=false)
        {
            if (bookScope == null) StartBook(DefaultBookScope());
            if (!inventoryPanel.activeSelf && bookmarks.TryGetValue(bookScope,out var closed) &&
                (closed.category!=tag || closed.index!=index || closed.recent!=recent || !string.IsNullOrEmpty(closed.query)))
                trail.Add(closed);
            if (inventoryPanel.activeSelf)
            {
                var current=CurrentPage();
                if (current.category==tag && current.index==index && current.recent==recent && string.IsNullOrEmpty(current.query)) return;
                // The category picker is a detour. Back from the new category returns to the products.
                if (!current.index || trail.Count==0) trail.Add(current);
            }
            if (trail.Count>24) trail.RemoveAt(0);
            ReadPage(new BookPage { category=tag,index=index,recent=recent,scroll=1 });
        }

        string DefaultBookScope() => Session.Document.Find(SelectedId) is HouseNode house ? house.id : ActiveAreaLayer()?.id ?? ToolFloor()?.id;

        void OpenScopedBook(BuildingNode node)
        {
            if (inventoryPanel.activeSelf && scopedInventoryId==node.id) { CloseBook(); return; }
            StartBook(node.id);
            ReadPage(bookmarks.TryGetValue(bookScope,out var page) ? page : new BookPage {scroll=1});
        }

        void ResetBookNavigation()
        {
            bookmarks.Clear();
            bookTrails.Clear();
            trail=new List<BookPage>();
            bookScope=placementBookScope=returnSelection=null;
            resumeAfterCancel=false;
        }

        internal bool HandleHandbookEscape() =>
            UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true && CancelBuildOperation();

        void BackPage()
        {
            if (trail.Count==0) { CloseBook(); return; }
            int i=trail.Count-1;
            var page=trail[i];
            trail.RemoveAt(i);
            ReadPage(page);
        }

        bool ResumeBookAfterCancel()
        {
            if (!resumeAfterCancel || placementBookScope==null || !bookmarks.TryGetValue(placementBookScope,out var page)) return false;
            resumeAfterCancel=false;
            bookScope=placementBookScope;
            ReadPage(page);
            return true;
        }

        void CloseBook()
        {
            var selection=returnSelection;
            bool restore=bookScope!=null;
            CloseInventoryPanels();
            if (HoldingRailing) placing = false;
            if (restore) SelectedId=Session.Document.Find(selection)?.id;
            Refresh();
            if (restore)
            {
                returnPath.Restore(ActiveCurve?.Tool);
                if (Session.Document.Find(returnStructure) != null && GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI house)
                    house.ResumeStructure(returnStructure);
            }
            returnStructure = null;
        }

        internal static Button PaperButton(Button template, Transform parent, string caption, UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(template, parent, false);
            button.name = caption;
            button.onClick = new Button.ButtonClickedEvent();
            if (action != null) button.onClick.AddListener(action);
            button.interactable = true;
            button.gameObject.SetActive(true);
            Caption(button, caption);
            return button;
        }

        internal static void Caption(Button button, string value)
        {
            var label = button.GetComponentInChildren<Text>(true);
            label.text = value;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(4,1);
            rect.offsetMax = new Vector2(-4,-1);
            label.alignment = TextAnchor.MiddleCenter;
        }

        internal static void TopLeft(Component item, float x, float y, float width, float height)
        {
            var rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        BuildingRightPanelStack rightPanels;

        internal void RegisterRightPanel(GameObject view, BuildingPanelRow row, int order = 0)
        {
            if (!rightPanels)
                rightPanels = panel.GetComponent<BuildingRightPanelStack>() ?? panel.AddComponent<BuildingRightPanelStack>();
            rightPanels.Register((RectTransform)view.transform,row,order);
        }

        private void BindHandbook()
        {
            RectTransform rectTransform = (RectTransform)close.transform.parent;
            RegisterRightPanel(rectTransform.gameObject, BuildingPanelRow.Commands);
            Caption(close, GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.3"));
            returnFromDetail = PaperButton(close, rectTransform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook"), delegate
            {
                HouseEditorUI houseEditorUI = GetComponent<HouseBuildingHandler>()?.UI as HouseEditorUI;
                CurvePathBuildingHandler activeCurve = ActiveCurve;
                if ((object)activeCurve != null)
                {
                    activeCurve.PausePointEditing();
                }
                else if ((bool)houseEditorUI && houseEditorUI.BuildingMode)
                {
                    houseEditorUI.ReturnToWholeHouse();
                }
            });
            returnFromDetail.gameObject.SetActive(false);
            options = PaperButton(undo, rectTransform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.2"), delegate
            {
                SetBuildOptions(!optionsOpen);
            });
            handbook = PaperButton(close, toolBar.transform, GameText.Get("ui.handbook"), ToggleHandbook);
            handbook.transform.SetAsFirstSibling();
            LayoutElement layoutElement = handbook.GetComponent<LayoutElement>() ?? handbook.gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = 52f;
            layoutElement.preferredHeight = 46f;
            sections = PaperButton(save, inventoryPanel.transform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.3"), delegate
            {
                if (indexOpen && trail.Count > 0)
                {
                    BackPage();
                }
                else
                {
                    OpenPage(null, !indexOpen);
                }
            });
            recentPage = PaperButton(save, inventoryPanel.transform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.4"), delegate
            {
                OpenPage(null, index: false, recent: true);
            });
            categoriesPanel.transform.SetParent(inventoryPanel.transform, false);
            TopLeft(categoriesPanel.transform, 16f, 134f, 280f, 376f);
            categoriesPanel.GetComponent<Image>().color = new Color32(246, 237, 212, 255);
            VerticalLayoutGroup component = categoriesPanel.GetComponent<VerticalLayoutGroup>();
            if ((bool)component)
            {
                component.spacing = 2f;
                component.childForceExpandHeight = false;
            }
            Button button = PaperButton(save, inventoryPanel.transform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.5"), ToggleHandbook);
            previous = PaperButton(save, inventoryPanel.transform, GameText.Get("ui.back"), BackPage);
            continuousRail = QuickTab(delegate
            {
                ToggleRailingMode(RailingPlacement.AlongEdges);
            });
            freeRail = QuickTab(delegate
            {
                ToggleRailingMode(RailingPlacement.Free);
            });
            RectTransform viewport = inventoryScroll.viewport;
            viewport.offsetMax = new Vector2(viewport.offsetMax.x, -136f);
            BuildActionIcon.Bind(undo, BuildActionIcon.Action.Undo);
            BuildActionIcon.Bind(options, BuildActionIcon.Action.Options);
            BuildActionIcon.Bind(returnFromDetail, BuildActionIcon.Action.Back);
            BuildActionIcon.Bind(redo, BuildActionIcon.Action.Redo);
            BuildActionIcon.Bind(save, BuildActionIcon.Action.Save);
            unsavedMark = BuildActionIcon.Stamp(save.transform, "Unsubmitted changes", Vector2.one, new Vector2(-6f, -6f), 7f);
            unsavedMark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            unsavedMark.color = new Color32(255, 186, 86, 255);
            unsavedMark.enabled = HasUnsavedChanges;
            BuildActionIcon.Bind(reload, BuildActionIcon.Action.Restore);
            BuildActionIcon.Bind(close, BuildActionIcon.Action.Done);
            BuildActionIcon.Bind(handbook, BuildActionIcon.Action.Book);
            BuildActionIcon.Bind(previous, BuildActionIcon.Action.Back);
            BuildActionIcon.Bind(button, BuildActionIcon.Action.Close);
            BuildActionIcon.Bind(recentPage, BuildActionIcon.Action.Recent);
            TopLeft(previous, 210f, 10f, 37f, 34f);
            TopLeft(button, 253f, 10f, 37f, 34f);
            TopLeft(sections, 16f, 94f, 226f, 36f);
            TopLeft(recentPage, 250f, 94f, 46f, 36f);
            SetBuildOptions(open: false);
        }

        Button QuickTab(UnityEngine.Events.UnityAction action)
        {
            var button=PaperButton(save,toolBar.transform,GameText.Get("IslandBuildingEditor.Handbook.QuickTab"),action);
            var layout=button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth=118;
            layout.preferredHeight=42;
            return button;
        }

        private void SetBuildOptions(bool open)
        {
            optionsOpen = open;
            Caption(options, open ? GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions") : GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.2"));
            TopLeft(undo, 7f, 7f, 42f, 40f);
            TopLeft(options, 54f, 7f, 42f, 40f);
            TopLeft(redo, 101f, 7f, 42f, 40f);
            TopLeft(save, 148f, 7f, 42f, 40f);
            TopLeft(reload, 195f, 7f, 42f, 40f);
            int num = (open ? 242 : 101);
            TopLeft(close, num, 7f, 48f, 40f);
            TopLeft(returnFromDetail, num, 7f, 48f, 40f);
            options.image.color = (open ? ((Color)new Color32(198, 166, 109, 255)) : undo.image.color);
            Caption(undo, GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.3"));
            Caption(redo, GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.4"));
            Caption(reload, GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.5"));
            saveCaption = GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.6");
            saveLabel.text = saveCaption;
            redo.gameObject.SetActive(open);
            save.gameObject.SetActive(open);
            reload.gameObject.SetActive(open);
            autoAlignment.gameObject.SetActive(open);
            islandClock.gameObject.SetActive(open);
            RectTransform rectTransform = (RectTransform)constructionBudget.transform.parent;
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, open ? 310 : 180);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, open ? 92 : 44);
            budgetTitle.SetActive(open);
            TopLeft(constructionBudget, open ? 16 : 42, open ? 30 : 6, open ? 284 : 132, open ? 60 : 32);
            budgetSessionRevision = -1;
            if (editing)
            {
                Refresh();
                UpdateConstructionBudget();
            }
        }

        void ToggleHandbook()
        {
            if (inventoryPanel.activeSelf) { CloseBook(); return; }
            StartBook(DefaultBookScope());
            ReadPage(bookmarks.TryGetValue(bookScope,out var page) ? page : new BookPage { index=true,scroll=1 });
        }

        private void PresentBuildHeader(bool special, string returnCaption)
        {
            bool flag = returnCaption != null;
            close.gameObject.SetActive(!special);
            returnFromDetail.gameObject.SetActive(flag);
            if (flag)
            {
                Caption(returnFromDetail, returnCaption);
            }
            ((RectTransform)close.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (optionsOpen ? 244 : 103) + ((flag || !special) ? 53 : 0));
        }

        internal void RefreshPathShortcuts(CurvePathTool path)
        {
            if (handbook && path.IsEditing && !placing) PresentHandbook();
        }

        void PresentHandbook()
        {
            if (!handbook) return;
            var interaction = Interaction;
            bool structure = interaction == BuildInteraction.Structure;
            bool special = interaction == BuildInteraction.Path || structure;
            var path = ActiveCurve?.Tool;
            PresentBuildHeader(special,structure ? GameText.Get("IslandBuildingEditor.Handbook.BindHandbook") : path ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook") : null);
            handbook.gameObject.SetActive(!special);
            bool holdingRail = HoldingRailing;
            Caption(handbook, inventoryPanel.activeSelf ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.2") : GameText.Get("ui.handbook"));
            bool browsing = HandbookOpen;
            previous.gameObject.SetActive(browsing && trail.Count>0);
            var doc = Session.Document;
            var node = doc.Find(browsing ? returnStructure ?? returnSelection : SelectedId);
            bool shortcuts = !structure && !placing && !replacingFromCatalog &&
                (!inventoryPanel.activeSelf || browsing) && (!path || path.CanUsePathActions || browsing);
            bool railModes = holdingRail;
            continuousRail.gameObject.SetActive(railModes);
            freeRail.gameObject.SetActive(railModes);
            if (railModes)
            {
                Caption(continuousRail,railingMode == RailingPlacement.AlongEdges ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.3") : GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.4"));
                Caption(freeRail,railingMode == RailingPlacement.Free ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.5") : GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.6"));
            }
            int shortcutCount = 0;
            if (shortcuts)
                shortcutCount = PresentCategories(node,browsing ? doc.Find(bookScope) as HouseFloorNode :
                    node is HouseNode ? null : ToolFloor(),footerCategories,toolBar.transform,tag => OpenCategoryShortcut(tag));
            else
                foreach (var button in footerCategories) button.gameObject.SetActive(false);
            sections.gameObject.SetActive(browsing);
            recentPage.gameObject.SetActive(browsing);
            recentPage.interactable = recentItems.Count > 0;
            bool indexVisible = browsing && indexOpen && string.IsNullOrWhiteSpace(inventorySearch.text);
            categoriesPanel.SetActive(indexVisible);
            inventoryScroll.viewport.gameObject.SetActive(!indexVisible);
            Caption(sections, indexVisible ? GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.3") : categorySidebar.Caption(inventoryCategory) + " ▾");
            foreach (var button in new[]{ selectTool, buildingTool, boardwalkTool, furnitureTool, landscapeTool, recentTool })
                button.gameObject.SetActive(false);
            toolBar.GetComponent<Image>().enabled = !special || shortcutCount > 0;
            var bar = (RectTransform)toolBar.transform;
            float width = (special ? 12 : optionsOpen ? 370 : 166) + (railModes ? 256 : shortcutCount * (HandbookShortcut.Size + 6));
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            group.gameObject.SetActive(optionsOpen && !special && group.gameObject.activeSelf);
            ungroup.gameObject.SetActive(optionsOpen && !special && ungroup.gameObject.activeSelf);
        }
        private Image unsavedMark;
    }
}

