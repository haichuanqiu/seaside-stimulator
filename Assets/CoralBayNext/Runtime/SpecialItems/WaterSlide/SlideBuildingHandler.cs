using UnityEngine.UI;
using System;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class SlideBuildingHandler : SpecialBuildingHandler
    {
        public override string NodeKind => SlideNode.Kind;
        public WaterSlideDefinition slideDefinition;
        public override string DefinitionId => slideDefinition ? slideDefinition.id : null;
        public override Sprite Icon => slideDefinition ? slideDefinition.icon : null;
        WaterSlidePathEditor Editor => GetComponent<WaterSlidePathEditor>();
        public override bool IsEditing => Editor && Editor.IsEditing;
        public override void ValidateConfiguration(){if(!slideDefinition||!slideDefinition.basePrefab||!slideDefinition.basePrefab.surfaceMaterial)throw new InvalidOperationException("滑梯定义或材质缺失。");}
        public override void CloseEditor(){if(Editor&&Editor.editSlide)Editor.editSlide.gameObject.SetActive(false);if(Editor)Editor.End();}
        public override void RefreshSelection(BuildingNode node){if(Editor&&Editor.editSlide){Editor.editSlide.interactable=Supports(node);Editor.editSlide.gameObject.SetActive(Supports(node));}if(Editor)Editor.SelectionChanged();}
        public override bool Supports(BuildingNode node) => node is SlideNode;
        public override string Create(BuildingSession session, string definitionId, string parentId, Vector3 position)
        {
            var id = Guid.NewGuid().ToString("N");
            session.Execute("放置水滑梯", d => d.nodes.Add(new SlideNode { id = id, parentId = parentId, name = slideDefinition.displayName, definitionId = DefinitionId, transform = new NodeTransform { position = position } }));
            return id;
        }
        public override void CreateView(BuildingNode node, GameObject root) => Instantiate(slideDefinition.basePrefab,root.transform,false);
        public override void SyncView(BuildingNode node, GameObject root, BuildingDocument document, PathAnchorResolver anchors) => root.GetComponentInChildren<WaterSlideView>().Sync((SlideNode)node, slideDefinition);
        public override bool BeginPlacedItemEdit(BuildingDefinition definition)
        {
            Editor.Begin(lastEndpoint: true);
            return IsEditing;
        }
    }
}
