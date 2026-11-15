using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CoralBayNext.Presentation
{
    // A row is both a drag source and a drop target; the root row is drop-only.
    [RequireComponent(typeof(Button))]
    public sealed class IslandHierarchyRow : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
    {
        IslandBuildingEditor editor;
        public string NodeId {get;private set;}
        public void Bind(IslandBuildingEditor owner,string nodeId){editor=owner;NodeId=nodeId;}
        public void OnBeginDrag(PointerEventData eventData)
        {
            if(string.IsNullOrEmpty(NodeId))return;
            editor.BeginHierarchyDrag(NodeId);
        }
        public void OnDrag(PointerEventData eventData) { }
        public void OnEndDrag(PointerEventData eventData){editor.EndHierarchyDrag();}
        public void OnDrop(PointerEventData eventData)
        {
            var source=eventData.pointerDrag?eventData.pointerDrag.GetComponent<IslandHierarchyRow>():null;
            if(source&&source.editor==editor&&!string.IsNullOrEmpty(source.NodeId))editor.MoveHierarchyNode(source.NodeId,NodeId);
        }
    }
}
