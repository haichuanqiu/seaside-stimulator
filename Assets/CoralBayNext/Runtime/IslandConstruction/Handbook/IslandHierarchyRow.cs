using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // A row is both a drag source and a drop target; the root row is drop-only.
    [RequireComponent(typeof(Button))]
    public sealed class IslandHierarchyRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        public LayoutElement indent;
        IslandBuildingEditor editor;
        public string NodeId {get;private set;}

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!string.IsNullOrEmpty(NodeId))
            {
                eventData.eligibleForClick = false;
                thumbnail.canvasRenderer.SetAlpha(0.45f);
            }
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (!scroll || string.IsNullOrEmpty(NodeId))
            {
                return;
            }
            RectTransform viewport = scroll.viewport;
            float num = scroll.content.rect.height - viewport.rect.height;
            if (!(num <= 0f) && RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, eventData.position, eventData.pressEventCamera, out var localPoint))
            {
                float num2 = Mathf.Clamp01((localPoint.y - viewport.rect.yMax + 32f) / 32f) - Mathf.Clamp01((viewport.rect.yMin + 32f - localPoint.y) / 32f);
                if (num2 != 0f)
                {
                    scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + num2 * 360f * Time.unscaledDeltaTime / num);
                }
            }
        }
        public void OnEndDrag(PointerEventData eventData)
        {
            thumbnail.canvasRenderer.SetAlpha(1f);
        }
        public void OnDrop(PointerEventData eventData)
        {
            IslandHierarchyRow islandHierarchyRow = (eventData.pointerDrag ? eventData.pointerDrag.GetComponent<IslandHierarchyRow>() : null);
            if (NodeId != null && (bool)islandHierarchyRow && islandHierarchyRow != this && islandHierarchyRow.editor == editor && !string.IsNullOrEmpty(islandHierarchyRow.NodeId))
            {
                editor.MoveHierarchyNode(islandHierarchyRow.NodeId, NodeId);
            }
        }
        public Image thumbnail;

        public Image arrow;

        public Text label;

        public Button disclosure;

        private ScrollRect scroll;

        public void Bind(IslandBuildingEditor owner, string nodeId)
        {
            editor = owner;
            NodeId = nodeId;
            scroll = GetComponentInParent<ScrollRect>(true);
            if (nodeId.Length != 0)
            {
                GetComponent<Button>().onClick.AddListener(delegate
                {
                    editor.SelectHierarchyRow(NodeId);
                });
            }
            disclosure.onClick.AddListener(delegate
            {
                editor.ToggleHierarchyBranch(NodeId);
            });
        }

        internal void BindCollection(IslandBuildingEditor owner, string key)
        {
            editor = owner;
            disclosure.onClick.AddListener(delegate
            {
                editor.ToggleHierarchyBranch(key);
            });
            GetComponent<Button>().onClick.AddListener(delegate
            {
                editor.ToggleHierarchyBranch(key);
            });
        }

        public void Show(string title, Sprite icon, int depth, bool branch, bool expanded, bool selected)
        {
            label.text = title;
            indent.preferredWidth = Mathf.Min(depth * 14, 84);
            thumbnail.sprite = icon;
            disclosure.gameObject.SetActive(branch);
            arrow.rectTransform.localEulerAngles = new Vector3(0f, 0f, expanded ? 90 : 180);
            GetComponent<Image>().color = (selected ? IslandPaper.Teal : IslandPaper.Row);
            label.color = (selected ? IslandPaper.Paper : IslandPaper.Ink);
            arrow.color = label.color;
        }
    }
}
