using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using PearlTide.Model;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.Linq;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.UI;

namespace PearlTide.Presentation
{
    internal sealed class BuildHandbookController
    {
        readonly IslandBuildingEditor _owner;
        internal BuildHandbookController(IslandBuildingEditor _owner) => this._owner = _owner;

        internal struct BookPage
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
        CurvePathTool.SelectionBookmark returnPath;
        string returnStructure;
        internal string Scope => bookScope;
        internal string Bookmark => bookmarkedItem;
        internal void ClearScope() => bookScope = null;
        internal void ReturnToStructure(string id) => returnStructure = id;
        internal void ReturnToSelection(string target)
        {
            returnSelection = target;
            returnStructure = null;
            returnPath = default;
        }

        internal void RememberPlacement(string id)
        {
            resumeAfterCancel = bookScope != null && _owner.inventoryPanel.activeSelf;
            placementBookScope = bookScope;
            if (resumeAfterCancel) bookmarkedItem = id;
        }

        internal void FollowFloor(string target)
        {
            if (!resumeAfterCancel || placementBookScope == null || placementBookScope == target) return;
            if (bookmarks.TryGetValue(placementBookScope,out var page)) bookmarks[target] = page;
            placementBookScope = returnSelection = target;
        }

        Button previous, continuousRail, freeRail;

        internal IEnumerable<string> ShortcutTags(BuildingNode node, HouseFloorNode floor)
        {
            var doc = _owner.Session.Document;
            IEnumerable<BuildingNode> selection = new[] { node };
            if (node is GroupNode)
                selection = selection.Concat(doc.SubtreeIds(node.id).Where(id => id != node.id)
                    .OrderBy(id => id,System.StringComparer.Ordinal).Select(doc.Require));
            foreach (var member in selection)
            {
                var tags = member is GroupNode group ? group.shortcutTags : _owner.DefinitionForNode(member)?.shortcutTags;
                if (tags != null)
                    foreach (var tag in tags) yield return tag;
                if (member is HouseFloorNode level) yield return level.index >= 0 ? "interior" : "terrace";
            }
        }
        internal HashSet<string> AvailableShortcutSections(HouseFloorNode floor)
        {

            HashSet<string> Collect() => new HashSet<string>(_owner.ToolsFeature.BookDefinitions(floor)
                .SelectMany(definition => definition.tags ?? System.Array.Empty<string>()));

            if (_owner.indexedCatalogVersion != _owner.catalog.Version)
            {
                _owner.shortcutSections.Clear();
                _owner.indexedCatalogVersion = _owner.catalog.Version;
            }
            int scope = floor == null ? 0 : floor.index >= 0 ? 1 : 2;
            if (!_owner.shortcutSections.TryGetValue(scope,out var tags)) _owner.shortcutSections.Add(scope,tags = Collect());
            return tags;
        }

        internal BookPage CurrentPage() => new BookPage { category=_owner.inventoryCategory, query=_owner.inventorySearch.text,
            index=_owner.indexOpen, recent=_owner.recentCatalog, item=bookmarkedItem, scroll=_owner.inventoryScroll.verticalNormalizedPosition };

        internal void RememberBook()
        {
            if (bookScope != null && _owner.inventoryPanel.activeSelf) bookmarks[bookScope] = CurrentPage();
        }

        internal void StartBook(string scope)
        {
            returnSelection = _owner.SelectedId;
            var path = _owner.ActiveCurve?.Tool;
            returnPath = path && path.CanUsePathActions ? new CurvePathTool.SelectionBookmark(path) : default;
            returnStructure = null;
            bookScope = scope ?? "";
            if (!bookTrails.TryGetValue(bookScope,out trail)) bookTrails[bookScope]=trail=new List<BookPage>();
        }

        internal void ReadPage(BookPage page)
        {
            var scope = bookScope;
            var selection = returnSelection;
            _owner.ToolsFeature.CloseInventoryPanels();
            _owner.placing = false;
            _owner.ClearSelectionHandles();
            bookmarkedItem=page.item;
            var parent = _owner.Session.Document.Find(scope);
            _owner.SelectedId = parent?.id;
            if (parent != null) _owner.ToolsFeature.OpenScopedInventory(parent,page.category,page.recent);
            else
            {
                _owner.inventoryCategory = page.category;
                _owner.recentCatalog = page.recent;
                _owner.ShowInventoryChoices(d => page.recent || page.category == null || d.HasTag(page.category),
                    d=>_owner.BeginPlacement(d.id),page.recent ? _owner.recentItems.Select(_owner.catalog.FindDefinition).Where(d=>d) : null,true);
                _owner.inventoryPanel.SetActive(true);
            }
            bookScope = scope;
            returnSelection = selection;
            _owner.indexOpen = page.index;
            if (!string.IsNullOrEmpty(page.query))
            {
                _owner.inventorySearch.SetTextWithoutNotify(page.query);
                _owner.PopulateInventory();
            }
            _owner.Refresh();
            Canvas.ForceUpdateCanvases();
            _owner.inventoryScroll.StopMovement();
            _owner.inventoryScroll.verticalNormalizedPosition = page.scroll;
        }

        internal void OpenPage(string tag=null,bool index=false,bool recent=false)
        {
            if (bookScope == null) StartBook(DefaultBookScope());
            if (!_owner.inventoryPanel.activeSelf && bookmarks.TryGetValue(bookScope,out var closed) &&
                (closed.category!=tag || closed.index!=index || closed.recent!=recent || !string.IsNullOrEmpty(closed.query)))
                trail.Add(closed);
            if (_owner.inventoryPanel.activeSelf)
            {
                var current=CurrentPage();
                if (current.category==tag && current.index==index && current.recent==recent && string.IsNullOrEmpty(current.query)) return;
                // The category picker is a detour. Back from the new category returns to the products.
                if (!current.index || trail.Count==0) trail.Add(current);
            }
            if (trail.Count>24) trail.RemoveAt(0);
            ReadPage(new BookPage { category=tag,index=index,recent=recent,scroll=1 });
        }

        string DefaultBookScope() => _owner.Session.Document.Find(_owner.SelectedId) is HouseNode house ? house.id : _owner.AreaContextFeature.ActiveAreaLayer()?.id ?? _owner.ToolsFeature.ToolFloor()?.id;

        internal void OpenScopedBook(BuildingNode node)
        {
            if (_owner.inventoryPanel.activeSelf && _owner.scopedInventoryId==node.id) { CloseBook(); return; }
            StartBook(node.id);
            ReadPage(bookmarks.TryGetValue(bookScope,out var page) ? page : new BookPage {scroll=1});
        }

        internal void ResetBookNavigation()
        {
            bookmarks.Clear();
            bookTrails.Clear();
            trail=new List<BookPage>();
            bookScope=placementBookScope=returnSelection=null;
            resumeAfterCancel=false;
        }

        internal void BackPage()
        {
            if (trail.Count==0) { CloseBook(); return; }
            int i=trail.Count-1;
            var page=trail[i];
            trail.RemoveAt(i);
            ReadPage(page);
        }

        internal bool ResumeBookAfterCancel()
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
            _owner.ToolsFeature.CloseInventoryPanels();
            if (_owner.HoldingRailing) _owner.placing = false;
            if (restore) _owner.SelectedId=_owner.Session.Document.Find(selection)?.id;
            _owner.Refresh();
            if (restore)
            {
                returnPath.Restore(_owner.ActiveCurve?.Tool);
                if (_owner.Session.Document.Find(returnStructure) != null && _owner.GetComponent<HouseBuildingHandler>()?.UI is HouseEditorUI house)
                    house.ResumeStructure(returnStructure);
            }
            returnStructure = null;
        }

        internal void BindHandbook()
        {
            RectTransform rectTransform = (RectTransform)_owner.close.transform.parent;
            _owner.RegisterRightPanel(rectTransform.gameObject, BuildingPanelRow.Commands);
            IslandBuildingEditor.Caption(_owner.close, GameText.Get("IslandBuildingEditor.UpdateConstructionBudget.3"));
            _owner.returnFromDetail = IslandBuildingEditor.PaperButton(_owner.close, rectTransform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook"), delegate
            {
                HouseEditorUI houseEditorUI = _owner.GetComponent<HouseBuildingHandler>()?.UI as HouseEditorUI;
                CurvePathBuildingHandler activeCurve = _owner.ActiveCurve;
                if ((object)activeCurve != null)
                {
                    activeCurve.PausePointEditing();
                }
                else if ((bool)houseEditorUI && houseEditorUI.BuildingMode)
                {
                    houseEditorUI.ReturnToWholeHouse();
                }
            });
            _owner.returnFromDetail.gameObject.SetActive(false);
            _owner.options = IslandBuildingEditor.PaperButton(_owner.undo, rectTransform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.2"), delegate
            {
                SetBuildOptions(!_owner.optionsOpen);
            });
            _owner.handbook = IslandBuildingEditor.PaperButton(_owner.close, _owner.toolBar.transform, GameText.Get("ui.handbook"), ToggleHandbook);
            _owner.handbook.transform.SetAsFirstSibling();
            LayoutElement layoutElement = _owner.handbook.GetComponent<LayoutElement>() ?? _owner.handbook.gameObject.AddComponent<LayoutElement>();
            layoutElement.preferredWidth = 52f;
            layoutElement.preferredHeight = 46f;
            _owner.sections = IslandBuildingEditor.PaperButton(_owner.save, _owner.inventoryPanel.transform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.3"), delegate
            {
                if (_owner.indexOpen && trail.Count > 0)
                {
                    BackPage();
                }
                else
                {
                    OpenPage(null, !_owner.indexOpen);
                }
            });
            _owner.recentPage = IslandBuildingEditor.PaperButton(_owner.save, _owner.inventoryPanel.transform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.4"), delegate
            {
                OpenPage(null, index: false, recent: true);
            });
            _owner.categoriesPanel.transform.SetParent(_owner.inventoryPanel.transform, false);
            IslandBuildingEditor.TopLeft(_owner.categoriesPanel.transform, 16f, 134f, 280f, 376f);
            _owner.categoriesPanel.GetComponent<Image>().color = new Color32(246, 237, 212, 255);
            VerticalLayoutGroup component = _owner.categoriesPanel.GetComponent<VerticalLayoutGroup>();
            if ((bool)component)
            {
                component.spacing = 2f;
                component.childForceExpandHeight = false;
            }
            Button button = IslandBuildingEditor.PaperButton(_owner.save, _owner.inventoryPanel.transform, GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.5"), ToggleHandbook);
            previous = IslandBuildingEditor.PaperButton(_owner.save, _owner.inventoryPanel.transform, GameText.Get("ui.back"), BackPage);
            continuousRail = QuickTab(delegate
            {
                _owner.RailingPlacementFeature.ToggleRailingMode(IslandBuildingEditor.RailingPlacement.AlongEdges);
            });
            freeRail = QuickTab(delegate
            {
                _owner.RailingPlacementFeature.ToggleRailingMode(IslandBuildingEditor.RailingPlacement.Free);
            });
            RectTransform viewport = _owner.inventoryScroll.viewport;
            viewport.offsetMax = new Vector2(viewport.offsetMax.x, -136f);
            BuildActionIcon.Bind(_owner.undo, BuildActionIcon.Action.Undo);
            BuildActionIcon.Bind(_owner.options, BuildActionIcon.Action.Options);
            BuildActionIcon.Bind(_owner.returnFromDetail, BuildActionIcon.Action.Back);
            BuildActionIcon.Bind(_owner.redo, BuildActionIcon.Action.Redo);
            BuildActionIcon.Bind(_owner.save, BuildActionIcon.Action.Save);
            _owner.unsavedMark = BuildActionIcon.Stamp(_owner.save.transform, "Unsubmitted changes", Vector2.one, new Vector2(-6f, -6f), 7f);
            _owner.unsavedMark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _owner.unsavedMark.color = new Color32(255, 186, 86, 255);
            _owner.unsavedMark.enabled = _owner.HasUnsavedChanges;
            BuildActionIcon.Bind(_owner.reload, BuildActionIcon.Action.Restore);
            BuildActionIcon.Bind(_owner.close, BuildActionIcon.Action.Done);
            BuildActionIcon.Bind(_owner.handbook, BuildActionIcon.Action.Book);
            BuildActionIcon.Bind(previous, BuildActionIcon.Action.Back);
            BuildActionIcon.Bind(button, BuildActionIcon.Action.Close);
            BuildActionIcon.Bind(_owner.recentPage, BuildActionIcon.Action.Recent);
            IslandBuildingEditor.TopLeft(previous, 210f, 10f, 37f, 34f);
            IslandBuildingEditor.TopLeft(button, 253f, 10f, 37f, 34f);
            IslandBuildingEditor.TopLeft(_owner.sections, 16f, 94f, 226f, 36f);
            IslandBuildingEditor.TopLeft(_owner.recentPage, 250f, 94f, 46f, 36f);
            SetBuildOptions(open: false);
        }

        Button QuickTab(UnityEngine.Events.UnityAction action)
        {
            var button=IslandBuildingEditor.PaperButton(_owner.save,_owner.toolBar.transform,GameText.Get("IslandBuildingEditor.Handbook.QuickTab"),action);
            var layout=button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth=118;
            layout.preferredHeight=42;
            return button;
        }

        internal void SetBuildOptions(bool open)
        {
            _owner.optionsOpen = open;
            IslandBuildingEditor.Caption(_owner.options, open ? GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions") : GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.2"));
            IslandBuildingEditor.TopLeft(_owner.undo, 7f, 7f, 42f, 40f);
            IslandBuildingEditor.TopLeft(_owner.options, 54f, 7f, 42f, 40f);
            IslandBuildingEditor.TopLeft(_owner.redo, 101f, 7f, 42f, 40f);
            IslandBuildingEditor.TopLeft(_owner.save, 148f, 7f, 42f, 40f);
            IslandBuildingEditor.TopLeft(_owner.reload, 195f, 7f, 42f, 40f);
            int num = (open ? 242 : 101);
            IslandBuildingEditor.TopLeft(_owner.close, num, 7f, 48f, 40f);
            IslandBuildingEditor.TopLeft(_owner.returnFromDetail, num, 7f, 48f, 40f);
            _owner.options.image.color = (open ? ((Color)new Color32(198, 166, 109, 255)) : _owner.undo.image.color);
            IslandBuildingEditor.Caption(_owner.undo, GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.3"));
            IslandBuildingEditor.Caption(_owner.redo, GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.4"));
            IslandBuildingEditor.Caption(_owner.reload, GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.5"));
            _owner.saveCaption = GameText.Get("IslandBuildingEditor.Handbook.SetBuildOptions.6");
            _owner.saveLabel.text = _owner.saveCaption;
            _owner.redo.gameObject.SetActive(open);
            _owner.save.gameObject.SetActive(open);
            _owner.reload.gameObject.SetActive(open);
            _owner.autoAlignment.gameObject.SetActive(open);
            _owner.islandClock.gameObject.SetActive(open);
            RectTransform rectTransform = (RectTransform)_owner.constructionBudget.transform.parent;
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, open ? 310 : 180);
            rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, open ? 92 : 44);
            _owner.budgetTitle.SetActive(open);
            IslandBuildingEditor.TopLeft(_owner.constructionBudget, open ? 16 : 42, open ? 30 : 6, open ? 284 : 132, open ? 60 : 32);
            _owner.Budget.Invalidate();
            if (_owner.editing)
            {
                _owner.Refresh();
                _owner.UpdateConstructionBudget();
            }
        }

        internal void ToggleHandbook()
        {
            if (_owner.inventoryPanel.activeSelf) { CloseBook(); return; }
            StartBook(DefaultBookScope());
            ReadPage(bookmarks.TryGetValue(bookScope,out var page) ? page : new BookPage { index=true,scroll=1 });
        }

        private void PresentBuildHeader(bool special, string returnCaption)
        {
            bool flag = returnCaption != null;
            _owner.close.gameObject.SetActive(!special);
            _owner.returnFromDetail.gameObject.SetActive(flag);
            if (flag)
            {
                IslandBuildingEditor.Caption(_owner.returnFromDetail, returnCaption);
            }
            ((RectTransform)_owner.close.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (_owner.optionsOpen ? 244 : 103) + ((flag || !special) ? 53 : 0));
        }

        internal void PresentHandbook()
        {
            if (!_owner.handbook) return;
            var interaction = _owner.Interaction;
            bool structure = interaction == IslandBuildingEditor.BuildInteraction.Structure;
            bool special = interaction == IslandBuildingEditor.BuildInteraction.Path || structure;
            var path = _owner.ActiveCurve?.Tool;
            PresentBuildHeader(special,structure ? GameText.Get("IslandBuildingEditor.Handbook.BindHandbook") : path ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook") : null);
            _owner.handbook.gameObject.SetActive(!special);
            bool holdingRail = _owner.HoldingRailing;
            IslandBuildingEditor.Caption(_owner.handbook, _owner.inventoryPanel.activeSelf ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.2") : GameText.Get("ui.handbook"));
            bool browsing = _owner.HandbookOpen;
            previous.gameObject.SetActive(browsing && trail.Count>0);
            var doc = _owner.Session.Document;
            var node = doc.Find(browsing ? returnStructure ?? returnSelection : _owner.SelectedId);
            bool shortcuts = !structure && !_owner.placing && !_owner.replacingFromCatalog &&
                (!_owner.inventoryPanel.activeSelf || browsing) && (!path || path.CanUsePathActions || browsing);
            bool railModes = holdingRail;
            continuousRail.gameObject.SetActive(railModes);
            freeRail.gameObject.SetActive(railModes);
            if (railModes)
            {
                IslandBuildingEditor.Caption(continuousRail,_owner.railingMode == IslandBuildingEditor.RailingPlacement.AlongEdges ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.3") : GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.4"));
                IslandBuildingEditor.Caption(freeRail,_owner.railingMode == IslandBuildingEditor.RailingPlacement.Free ? GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.5") : GameText.Get("IslandBuildingEditor.Handbook.PresentHandbook.6"));
            }
            int shortcutCount = 0;
            if (shortcuts)
                shortcutCount = _owner.PresentCategories(node,browsing ? doc.Find(bookScope) as HouseFloorNode :
                    node is HouseNode ? null : _owner.ToolsFeature.ToolFloor(),_owner.footerCategories,_owner.toolBar.transform,tag => _owner.OpenCategoryShortcut(tag));
            else
                foreach (var button in _owner.footerCategories) button.gameObject.SetActive(false);
            _owner.sections.gameObject.SetActive(browsing);
            _owner.recentPage.gameObject.SetActive(browsing);
            _owner.recentPage.interactable = _owner.recentItems.Count > 0;
            bool indexVisible = browsing && _owner.indexOpen && string.IsNullOrWhiteSpace(_owner.inventorySearch.text);
            _owner.categoriesPanel.SetActive(indexVisible);
            _owner.inventoryScroll.viewport.gameObject.SetActive(!indexVisible);
            IslandBuildingEditor.Caption(_owner.sections, indexVisible ? GameText.Get("IslandBuildingEditor.Handbook.BindHandbook.3") : _owner.categorySidebar.Caption(_owner.inventoryCategory) + " ▾");
            foreach (var button in new[]{ _owner.selectTool, _owner.buildingTool, _owner.boardwalkTool, _owner.furnitureTool, _owner.landscapeTool, _owner.recentTool })
                button.gameObject.SetActive(false);
            _owner.toolBar.GetComponent<Image>().enabled = !special || shortcutCount > 0;
            var bar = (RectTransform)_owner.toolBar.transform;
            float width = (special ? 12 : _owner.optionsOpen ? 370 : 166) + (railModes ? 256 : shortcutCount * (HandbookShortcut.Size + 6));
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
            _owner.group.gameObject.SetActive(_owner.optionsOpen && !special && _owner.group.gameObject.activeSelf);
            _owner.ungroup.gameObject.SetActive(_owner.optionsOpen && !special && _owner.ungroup.gameObject.activeSelf);
        }
    }
}
