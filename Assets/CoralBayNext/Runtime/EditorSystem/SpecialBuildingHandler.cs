using CoralBayNext.Model.Buildings;
using CoralBayNext.Model;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // A special type owns creation and visualisation of its own nodes.
    public abstract class SpecialBuildingHandler : MonoBehaviour
    {
        protected IslandBuildingEditor Owner => GetComponent<IslandBuildingEditor>();
        public SpecialEditorUIView UI {get;private set;}
        SpecialEditorUIView uiPrefab;
        SpecialEditorUIView parkedUI;
        protected virtual bool RetainPanel => false;

        SpecialEditorUIView CreatePanel(BuildingDefinition definition)
        {
            var panel=Instantiate(definition.editorUIPrefab,Owner.panel.transform,false);
            panel.name=definition.id+" Editor UI";
            panel.Bind(Owner,this);
            if(panel.properties)panel.properties.Bind(Owner);
            return panel;
        }

        internal void PreparePanel()
        {
            if(!RetainPanel || UI || parkedUI)return;
            var definition=Owner.FindDefinition(DefinitionId);
            if(!definition || !definition.editorUIPrefab)return;
            uiPrefab=definition.editorUIPrefab;
            parkedUI=CreatePanel(definition);
            parkedUI.gameObject.SetActive(false);
        }
        public void UpdateUI(BuildingNode selected,BuildingNode context)
        {
            var definition=context==null?null:Owner.FindDefinition(NodeDefinitionId(context));
            if(!definition)
            {
                if(UI && RetainPanel)
                {
                    CloseEditor();
                    parkedUI=UI;
                    UI=null;
                    parkedUI.gameObject.SetActive(false);
                }
                else if(UI)ReleaseUI();
                return;
            }
            if(uiPrefab!=definition.editorUIPrefab)ReleaseUI();
            if(!UI)
            {
                if(!definition.editorUIPrefab)throw new System.InvalidOperationException("Missing Editor UI Prefab: "+definition.id);
                uiPrefab=definition.editorUIPrefab;
                UI=parkedUI?parkedUI:CreatePanel(definition);
                parkedUI=null;
                UI.gameObject.SetActive(true);
            }
            UI.SetSelected(Supports(selected));
            if(Supports(selected)&&UI.properties)UI.properties.Present(Owner);
        }
        public void ReleaseUI()
        {
            if(UI){CloseEditor();UI.gameObject.SetActive(false);Destroy(UI.gameObject);}
            if(parkedUI)Destroy(parkedUI.gameObject);
            UI=null;parkedUI=null;uiPrefab=null;
        }
        public abstract string DefinitionId { get; }
        // A special type may own a separate catalog without the shared editor knowing its type.
        public virtual BuildingItemCatalog DefinitionCatalog=>null;
        public virtual void PreserveReplacementState(BuildingSession session,BuildingNode previous,BuildingDefinition target,string replacementId) { }
        public virtual System.Collections.Generic.IEnumerable<string> ReplacementRemovals(BuildingNode previous,BuildingDefinition target)=>System.Array.Empty<string>();
        public virtual bool SupportsDefinition(string id)=>DefinitionId==id;
        public abstract bool Supports(BuildingNode node);
        public abstract string NodeDefinitionId(BuildingNode node);
        public abstract string Create(BuildingSession session, string definitionId, string parentId, Vector3 position);
        public abstract void CreateView(BuildingNode node, GameObject root);
        public virtual void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors) { }
        public virtual Transform ChildParent(BuildingNode node,GameObject root)=>root.transform;
        public virtual Sprite Icon => null;
        public virtual bool IsEditing => false;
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
        public virtual bool HandleSelectionAction()=>false;
        public virtual void RefreshActions(BuildingNode node) { }
        public virtual void RefreshContext(BuildingNode selected, BuildingNode ancestor) { }
        public virtual void RefreshChildSelection(BuildingNode selected, BuildingNode ancestor) { }
        public virtual bool AcceptsChild(BuildingNode parent, BuildingNode child)=>CanAddChildren(parent);
        public virtual bool PreparePlacement(string definitionId,BuildingNode selected,ref string parentId)=>true;
        public virtual bool TryResolvePlacement(BuildingDefinition definition,string parentId,RaycastHit hit,ref Vector3 position,ref float yaw,out string reason){reason=null;return true;}
        public virtual void ConfigurePlacedItem(BuildingDocument document,ItemNode item,BuildingItemDefinition definition) { }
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
