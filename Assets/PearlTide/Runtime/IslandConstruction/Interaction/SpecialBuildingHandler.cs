using PearlTide.Model.Buildings;
using PearlTide.Model;
using UnityEngine;

namespace PearlTide.Presentation
{
    // A special type owns creation and visualisation of its own nodes.
    public abstract class SpecialBuildingHandler : MonoBehaviour, ISelectionEditor
    {
        protected IslandBuildingEditor Owner => GetComponentInParent<IslandBuildingEditor>(true);
        public SpecialEditorUIView UI {get;private set;}
        SpecialEditorUIView uiPrefab;
        // Only containers with expensive geometry need a deferred pass once children exist.
        internal virtual bool SyncBeforeChildren => false;
        internal virtual System.Func<Awaitable> PrepareInitialView(GameObject root) => null;

        public abstract string NodeKind { get; }
        public virtual string ContainerKind => null;

        SpecialEditorUIView CreatePanel(BuildingDefinition definition)
        {
            var panel=Instantiate(definition.editorUIPrefab,Owner.panel.transform,false);
            panel.name=definition.id+" Editor UI";
            panel.Bind(Owner,this);
            if(panel.properties)panel.properties.Bind(Owner);
            return panel;
        }

        public void UpdateUI(BuildingNode selected,BuildingNode context)
        {
            var definition=context==null?null:Owner.FindDefinition(context.AssetId);
            if(!definition)
            {
                if (UI) ReleaseUI();
                return;
            }
            if(uiPrefab!=definition.editorUIPrefab)ReleaseUI();
            if(!UI)
            {
                if(!definition.editorUIPrefab)throw new System.InvalidOperationException("Missing Editor UI Prefab: "+definition.id);
                uiPrefab=definition.editorUIPrefab;
                UI=CreatePanel(definition);
                UI.gameObject.SetActive(true);
            }
            UI.SetSelected(Supports(selected));
            if(Supports(selected)&&UI.properties)UI.properties.Present(Owner);
        }
        public void ReleaseUI()
        {
            if(UI)
            {
                CloseEditor();
                var owner=Owner;
                // The selected special panel temporarily supplies the editor's property
                // controls. Restore the persistent controls before destroying that panel.
                if(owner && owner.ordinaryProperties && owner.propertiesPanel &&
                    (owner.propertiesPanel == UI.gameObject || owner.propertiesPanel.transform.IsChildOf(UI.transform)))
                    owner.ordinaryProperties.Present(owner);
                UI.gameObject.SetActive(false);
                Destroy(UI.gameObject);
            }
            UI=null;uiPrefab=null;
        }
        public abstract string DefinitionId { get; }
        // A special type may own a separate catalog without the shared editor knowing its type.
        public virtual BuildingItemCatalog DefinitionCatalog=>null;
        public virtual string CreateReplacement(BuildingSession session,BuildingNode previous,BuildingDefinition target,WorldPose pose)
        {
            var id=Create(session,target.id,previous.parentId,pose.Position);
            session.SetPose(id,pose);
            return id;
        }
        public virtual System.Collections.Generic.IEnumerable<string> ReplacementRemovals(BuildingNode previous,BuildingDefinition target)=>System.Array.Empty<string>();
        public virtual bool SupportsDefinition(string id)=>DefinitionId==id;
        public abstract bool Supports(BuildingNode node);
        public virtual bool RequiresPlacementDocument => false;
        public abstract string Create(BuildingSession session, string definitionId, string parentId, Vector3 position);
        public abstract void CreateView(BuildingNode node, GameObject root);
        public virtual void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors) { }
        public virtual Transform ChildParent(BuildingNode node,GameObject root)=>root.transform;
        public virtual Sprite Icon => null;
        public virtual bool IsEditing => false;
        public virtual bool CapturesDrag(Vector2 pixel) => false;
        // Context belongs to an ancestor; selection actions belong only to the selected type.
        public virtual bool AllowsContent => false;
        public virtual bool CanAddChildren(BuildingNode node)=>false;
        public virtual bool IsContainer(BuildingNode node)=>false;
        public virtual bool CanOpenInventory(BuildingNode node)=>true;
        public virtual bool ShowProperties(BuildingNode node)=>true;
        // Policies let special types control normal editor behavior without type checks in the editor.
        public virtual string RedirectSelection(BuildingNode node,BuildingDocument document)=>node.id;
        public virtual bool AllowScale(BuildingNode node)=>true;
        public virtual bool ShowTransformHandles(BuildingNode node)=>true;
        public virtual bool BeginPlacedItemEdit(BuildingDefinition definition) => false;
        public virtual bool HandleSelectionAction()=>false;
        public virtual void RefreshActions(BuildingNode node) { }
        public virtual void RefreshContext(BuildingNode selected, BuildingNode ancestor) { }
        public virtual bool AcceptsChild(BuildingNode parent, BuildingNode child)=>CanAddChildren(parent);
        public virtual bool PreparePlacement(string definitionId,BuildingNode selected,ref string parentId)=>true;
        public virtual bool TryResolvePlacement(BuildingDefinition definition,string parentId,RaycastHit hit,ref Vector3 position,ref float yaw,ref Vector3 dimensions,out string reason){reason=null;return true;}
        public virtual bool TryGetDragPlane(BuildingNode node,Transform target,out Plane plane){plane=default;return false;}
        public virtual bool ConstrainManipulation(BuildingNode node,Transform target)=>true;
        public virtual void Bind() { }
        public virtual void CloseEditor() { }
        public virtual void RefreshSelection(BuildingNode node) { }
        public virtual void ValidateConfiguration() { }
        public virtual void FindAnchor(BuildingNode node,Transform root,Vector3 position,ref float best,ref PathAnchorReference reference,ref Vector3 snapped) { }
        public virtual bool ApplyPose(BuildingDocument document,BuildingNode node,WorldPose pose)=>false;
    }
}
