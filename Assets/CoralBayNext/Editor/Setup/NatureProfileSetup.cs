using System;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace CoralBayNext.Editor
{
    public static class NatureProfileSetup
    {
        const string SharedPath="Assets/CoralBayNext/Prefabs/Nature/SharedIslandNature.prefab";
        [MenuItem("Tools/Coral Bay Next/Add Fish To Island Environments")]
        public static void AddFishToEnvironments()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>(FindObjectsInactive.Include);
            if(!flow||!flow.catalog)throw new InvalidOperationException("请打开已配置的 Arrival 场景。");
            var template=AssetDatabase.LoadAssetAtPath<GameObject>(SharedPath);
            if(!template||!template.GetComponent<IslandNatureProfile>())throw new InvalidOperationException("找不到现有的鱼群配置。");
            var paths=flow.catalog.islands.Where(i=>i&&i.environmentPrefab).Select(i=>AssetDatabase.GetAssetPath(i.environmentPrefab)).Distinct().ToArray();
            foreach(var path in paths)
            {
                if(string.IsNullOrEmpty(path))throw new InvalidOperationException("岛屿环境必须是 Prefab 资源。");
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if(root.GetComponentInChildren<IslandNatureProfile>(true))continue;
                    var schools=new GameObject("Fish Schools");schools.transform.SetParent(root.transform,false);
                    schools.transform.localPosition=template.transform.localPosition;schools.transform.localRotation=template.transform.localRotation;schools.transform.localScale=template.transform.localScale;
                    schools.AddComponent<IslandNatureProfile>();
                    foreach(var point in template.GetComponent<IslandNatureProfile>().GetSites())
                    {
                        var copy=Object.Instantiate(point.gameObject,schools.transform,false);copy.name=point.gameObject.name;
                        copy.transform.localPosition=point.transform.localPosition;copy.transform.localRotation=point.transform.localRotation;copy.transform.localScale=point.transform.localScale;
                    }
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();
        }
    }
}
