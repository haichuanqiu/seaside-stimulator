using System.IO;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Editor
{
    public static class ArrivalIslandSetup
    {
        public static void Install()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>();
            if(!flow)throw new System.InvalidOperationException("Open the arrival scene first.");
            foreach(var root in flow.gameObject.scene.GetRootGameObjects())
                if(root.name=="Island Content - loaded on entry"||root.name=="Island World - environment + saved layout")Object.DestroyImmediate(root);
            var previous=flow.GetComponent<ArrivalIslandWorld>();
            var managerRoot=GameObject.Find("Island Controller");if(!managerRoot)managerRoot=new GameObject("Island Controller");
            var controller=managerRoot.GetComponent<IslandController>();if(!controller)controller=managerRoot.AddComponent<IslandController>();
            var world=managerRoot.GetComponent<ArrivalIslandWorld>();if(!world)world=managerRoot.AddComponent<ArrivalIslandWorld>();
            if(previous){EditorUtility.CopySerialized(previous,world);Object.DestroyImmediate(previous);}
            controller.world=world;flow.islandController=controller;flow.islandWorld=world;
            var camera=GameObject.Find("Main Camera");
            if(!camera.GetComponent<IslandOrbitCamera>())camera.AddComponent<IslandOrbitCamera>();
            string folder="Assets/CoralBayNext/Data/ArrivalIslands";Directory.CreateDirectory(folder);
            var catalog=AssetDatabase.LoadAssetAtPath<ArrivalIslandCatalog>(folder+"/IslandCatalog.asset");
            if(!catalog){catalog=ScriptableObject.CreateInstance<ArrivalIslandCatalog>();AssetDatabase.CreateAsset(catalog,folder+"/IslandCatalog.asset");}
            string[] ids={"palm","blue-bay","sunset","sea-breeze","crescent","reef"};
            string[] names={"棕榈岛","蓝湾岛","落日岛","海风岛","月牙岛","礁石岛"};
            int[] xs={190,600,970,620,330,1010},ys={330,190,345,500,680,630},cost={0,0,0,25000,40000,60000},income={96,164,60,0,0,0},pending={640,2180,0,0,0,0};
            if(catalog.islands.Count==0)for(int i=0;i<ids.Length;i++)
            {
                var definition=AssetDatabase.LoadAssetAtPath<ArrivalIslandDefinition>(folder+"/"+ids[i]+".asset");
                if(!definition)throw new System.InvalidOperationException("Missing island definition: "+ids[i]);
                definition.displayName=names[i];definition.mapPosition=new Vector2(xs[i],-ys[i]);definition.purchasePrice=cost[i];definition.initiallyOwned=i<3;definition.initialIncome=income[i];definition.initialUncollected=pending[i];EditorUtility.SetDirty(definition);catalog.islands.Add(definition);
            }
            EditorUtility.SetDirty(catalog);flow.catalog=catalog;
            var map=flow.mapPage.transform;
            var template=map.Find("棕榈岛");
            if(template)
            {
                var copy=Object.Instantiate(template.gameObject);copy.name="Island Marker";
                var marker=copy.AddComponent<ArrivalIslandMarker>();marker.selection=copy.transform.Find("Selection highlight").gameObject;
                marker.icon=copy.transform.Find("Island placeholder/Vegetation").GetComponent<Image>();
                marker.button=copy.transform.Find("Select 棕榈岛").GetComponent<Button>();
                var texts=marker.button.GetComponentsInChildren<Text>();marker.label=texts[0];marker.badge=texts[1];
                UnityEditor.Events.UnityEventTools.RemovePersistentListener(marker.button.onClick,0);
                string prefabPath="Assets/CoralBayNext/Prefabs/ArrivalIslandMarker.prefab";
                var prefab=PrefabUtility.SaveAsPrefabAsset(copy,prefabPath);Object.DestroyImmediate(copy);flow.markerPrefab=prefab.GetComponent<ArrivalIslandMarker>();
                foreach(var name in names){var child=map.Find(name);if(child)Object.DestroyImmediate(child.gameObject);}
                var container=new GameObject("Island markers",typeof(RectTransform)).GetComponent<RectTransform>();container.SetParent(map,false);container.anchorMin=container.anchorMax=container.pivot=new Vector2(0,1);container.anchoredPosition=Vector2.zero;container.sizeDelta=new Vector2(1600,900);container.SetAsFirstSibling();flow.markerContainer=container;
            }
            if(!flow.markerPrefab)flow.markerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/ArrivalIslandMarker.prefab").GetComponent<ArrivalIslandMarker>();
            if(!flow.markerContainer)flow.markerContainer=map.Find("Island markers").GetComponent<RectTransform>();
            EditorUtility.SetDirty(flow);EditorUtility.SetDirty(world);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
        }
    }
}
