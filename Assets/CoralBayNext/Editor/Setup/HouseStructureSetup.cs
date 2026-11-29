using System;
using System.IO;
using System.Linq;
using CoralBayNext.Presentation;
using CoralBayNext.Model.Buildings;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace CoralBayNext.Editor
{
    public static class HouseStructureSetup
    {
        // The old villa mesh had a pre-cut doorway. Openings must instead come from runtime cutters.
        public static void MakeEastWallWhole(GameObject block)
        {
            var parts=block.GetComponentsInChildren<HouseVisualPart>(true);
            var west=parts.FirstOrDefault(p=>p.name=="West wall");
            var old=parts.Where(p=>p.name=="East wall left"||p.name=="East wall right"||p.name=="East door header").ToArray();
            if(old.Length==0)return;
            if(!west||old.Length!=3)throw new InvalidOperationException("原装体块墙体结构不完整，无法合并东墙。");
            var wall=Object.Instantiate(west.gameObject,west.transform.parent,false);wall.name="East wall";
            var position=west.transform.localPosition;position.x=-position.x;wall.transform.localPosition=position;
            wall.GetComponent<HouseVisualPart>().outwardNormal=Vector3.right;
            foreach(var part in old)Object.DestroyImmediate(part.gameObject);
        }        public static void CloseWallCorners(GameObject block)
        {
            var walls=block.GetComponentsInChildren<HouseVisualPart>(true).Where(p=>p.kind==HouseVisualPartKind.Wall).ToArray();
            var north=walls.FirstOrDefault(p=>p.name=="North wall");var south=walls.FirstOrDefault(p=>p.name=="South wall");
            var west=walls.FirstOrDefault(p=>p.name=="West wall");var east=walls.FirstOrDefault(p=>p.name=="East wall");
            if(!north||!south||!west||!east)throw new InvalidOperationException("房间墙体不完整，无法连接墙角。");
            float left=west.transform.localPosition.x-west.transform.localScale.x*.5f;
            float right=east.transform.localPosition.x+east.transform.localScale.x*.5f;
            foreach(var wall in new[]{north,south}){var pos=wall.transform.localPosition;var size=wall.transform.localScale;pos.x=(left+right)*.5f;size.x=right-left;wall.transform.localPosition=pos;wall.transform.localScale=size;}
        }        [MenuItem("Coral Bay Next/Install House Structure Browser")]
        public static void Install()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("请先停止运行。");
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            var model=PrefabUtility.LoadPrefabContents("Assets/CoralBayNext/Prefabs/SeaHouse.prefab");
            try
            {
                var source=model.transform.Find("OriginalHouseBlock");var block=Object.Instantiate(source.gameObject);block.name="OriginalHouseBlock";
                try
                {
                    MakeEastWallWhole(block);
                    CloseWallCorners(block);
                    var floorPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/HouseBlocks/OriginalHouseBlock.prefab");
                    var floor=floorPrefab?floorPrefab.transform.Find("Room Floor"):null;
                    if(floor&&!block.transform.Find("Room Floor"))Object.Instantiate(floor.gameObject,block.transform,false).name="Room Floor";
                    var ceiling=floorPrefab?floorPrefab.transform.Find("Room Ceiling"):null;
                    if(ceiling&&!block.transform.Find("Room Ceiling"))Object.Instantiate(ceiling.gameObject,block.transform,false).name="Room Ceiling";
                    foreach(var marker in block.GetComponentsInChildren<HouseStructureBlock>(true))Object.DestroyImmediate(marker);
                    foreach(var part in block.GetComponentsInChildren<HouseVisualPart>(true))
                    {
                        if(part.kind!=HouseVisualPartKind.Wall)continue;
                        var cut=part.GetComponent<RuntimeCutSurface>();if(!cut)cut=part.gameObject.AddComponent<RuntimeCutSurface>();cut.axis=Mathf.Abs(part.outwardNormal.x)>.5f?CutAxis.X:CutAxis.Z;
                    }
                    var view=block.GetComponent<HouseBlockView>();if(!view)view=block.AddComponent<HouseBlockView>();view.fixedGeometry=true;
                    PrefabUtility.SaveAsPrefabAsset(block,"Assets/CoralBayNext/Prefabs/HouseBlocks/OriginalHouseBlock.prefab");
                }
                finally{Object.DestroyImmediate(block);}
                var platform=Object.Instantiate(model.transform.Find("HouseBase").gameObject);platform.name="SeaPlatform";
                try
                {
                    foreach(var marker in platform.GetComponentsInChildren<HouseStructureBlock>(true))Object.DestroyImmediate(marker);
                    var prefab=PrefabUtility.SaveAsPrefabAsset(platform,"Assets/CoralBayNext/Prefabs/SeaPlatform.prefab");
                    const string path="Assets/CoralBayNext/Runtime/SpecialItems/SeaPlatform/sea-platform.asset";var definition=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(path);
                    if(!definition){definition=ScriptableObject.CreateInstance<BuildingItemDefinition>();AssetDatabase.CreateAsset(definition,path);}
                    definition.id="sea-platform";definition.displayName="海上平台";definition.itemType="sea-platform";definition.tags=new[]{"house","outdoor","structure"};definition.prefab=prefab;definition.supportsStructuralPlacement=true;definition.canCreateDirectly=true;EditorUtility.SetDirty(definition);catalog.Register(definition);
                }
                finally{Object.DestroyImmediate(platform);}
            }
            finally{PrefabUtility.UnloadPrefabContents(model);}
            const string uiPath="Assets/CoralBayNext/Prefabs/UI/sea-houseEditorUI.prefab";var root=PrefabUtility.LoadPrefabContents(uiPath);
            try
            {
                var ui=root.GetComponent<HouseEditorUI>();var panel=ui.structurePanel.GetComponent<RectTransform>();panel.anchorMin=panel.anchorMax=new Vector2(0,1);panel.pivot=new Vector2(0,1);panel.anchoredPosition=new Vector2(50,-170);panel.sizeDelta=new Vector2(390,470);
                var template=ui.structureRowTemplate;template.alignment=TextAnchor.MiddleLeft;template.fontSize=18;template.raycastTarget=true;
                var layout=template.GetComponent<LayoutElement>();layout.preferredHeight=42;
                var button=template.GetComponent<Button>();if(!button)button=template.gameObject.AddComponent<Button>();button.targetGraphic=template;button.transition=Selectable.Transition.None;
                foreach(var label in ui.structurePanel.GetComponentsInChildren<Text>(true))
                {if(label.text=="房屋组成 · 仅查看")label.text="当前别墅的结构层级";if(label.text.StartsWith("当前仅展示"))label.text="选中平台或体块，选择同类型物品替换。\nEsc 返回物品编辑";}
                PrefabUtility.SaveAsPrefabAsset(root,uiPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
            // Update authored starting layouts only. No runtime migration of player saves.
            foreach(string path in Directory.GetFiles("Assets/CoralBayNext/Data/ArrivalIslands","*-layout.json"))
            {
                var store=new BuildingStore(path,id=>catalog.FindDefinition(id));var doc=store.Decode(File.ReadAllText(path));bool changed=false;
                foreach(var house in doc.nodes.OfType<HouseNode>().ToArray())
                {
                    if(doc.Children(house.id).Any(n=>n is SpatialNode))continue;
                    var definition=catalog.FindDefinition(house.definitionId) as HouseDefinition;var assembly=HouseAssembly.Read(definition);
                    foreach(var part in assembly.structure)
                    {
                        var asset=catalog.FindDefinition(part.definitionId);SpatialNode node;
                        if(asset is HouseBlockDefinition b)node=new HouseBlockNode{definitionId=b.id,frontEave=b.defaultEave,backEave=b.defaultEave};else node=new ItemNode{itemId=asset.id};
                        node.id=Guid.NewGuid().ToString("N");node.parentId=house.id;node.name=asset.displayName;node.transform=new NodeTransform{position=house.transform.position+Quaternion.Euler(0,house.transform.yaw,0)*(part.position*house.transform.scale),yaw=house.transform.yaw+part.yaw,scale=house.transform.scale*part.scale};doc.nodes.Add(node);changed=true;
                    }
                }
                if(changed)File.WriteAllText(path,store.Encode(doc));
            }
            AssetDatabase.Refresh();
        }
    }
}
