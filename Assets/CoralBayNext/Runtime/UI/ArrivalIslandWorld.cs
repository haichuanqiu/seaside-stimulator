using CoralBayNext.Model;
using UnityEngine;
namespace CoralBayNext.Presentation
{
    // One scene camera; environment and layout are loaded from the selected island definition.
    public sealed class ArrivalIslandWorld : MonoBehaviour
    {
        [System.NonSerialized] public GameObject worldRoot;
        public int LoadedNodeCount {get;private set;}
        public ArrivalIslandDefinition CurrentIsland {get;private set;}
        public IslandBuildingEditor buildingEditor;
        GameObject environment;
        public Transform EnvironmentTransform => environment ? environment.transform : null;
        public void Open(ArrivalIslandDefinition definition)
        {
            if(!definition||!definition.environmentPrefab||!definition.layoutSave)
                throw new System.InvalidOperationException("请为这座岛配置环境 prefab 和布局存档。");
            Close();
            try
            {
                worldRoot=new GameObject("Island Runtime Content");worldRoot.transform.SetParent(transform,false);
                environment=Instantiate(definition.environmentPrefab,worldRoot.transform,false);
                environment.name=definition.islandId+" Environment";
                buildingEditor.LoadIsland(definition,worldRoot.transform);
                LoadedNodeCount=buildingEditor.Session.Document.nodes.Count;
                CurrentIsland=definition;worldRoot.SetActive(true);
            }
            catch {Close();throw;}
        }
        public void Close()
        {
            if(buildingEditor)buildingEditor.CloseIsland();
            if(worldRoot){worldRoot.SetActive(false);Destroy(worldRoot);worldRoot=null;}
            environment=null;
            LoadedNodeCount=0;CurrentIsland=null;
        }
    }
}
