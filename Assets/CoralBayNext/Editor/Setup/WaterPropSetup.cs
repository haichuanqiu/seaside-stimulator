using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using CoralBayNext.Presentation;
namespace CoralBayNext.Editor
{
    public static class WaterPropSetup
    {
        [MenuItem("Coral Bay Next/Setup/Import Water Props")]
        public static void Build()
        {
            const string prefabDir="Assets/CoralBayNext/Prefabs/WaterProps";
            Directory.CreateDirectory(prefabDir);AssetDatabase.Refresh();
            var catalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/BuildingItemCatalog.asset");
            string[] ids={"fruit-tray","drink-tray","coral-swim-ring","blue-swim-ring","double-float"};
            string[] names={"水果漂浮托盘","椰子饮品托盘","珊瑚色泳圈","蓝色泳圈","双人充气浮床"};
            for(int i=0;i<ids.Length;i++)
            {
                var files=Directory.GetFiles("Assets/CoralBayNext/Art/SourcePrefabs/WaterProps",(36+i)+"-*.prefab");
                if(files.Length!=1)throw new InvalidOperationException("Water prop source missing: "+(36+i));
                var source=AssetDatabase.LoadAssetAtPath<GameObject>(files[0].Replace('\\','/'));
                var instance=UnityEngine.Object.Instantiate(source);instance.name=names[i];var prop=instance.AddComponent<WalkFloatingProp>();
                if (i < 2) prop.hull = instance.transform.Find("Floating tray").GetComponent<Renderer>();
                prop.seating = i < 2 ? WalkFloatingProp.Seating.None : i == 4 ? WalkFloatingProp.Seating.DoubleMattress : WalkFloatingProp.Seating.Ring;
                var prefab=PrefabUtility.SaveAsPrefabAsset(instance,prefabDir+"/"+ids[i]+".prefab");UnityEngine.Object.DestroyImmediate(instance);
                string path=BuildingDefinitionPath.For(ids[i]);
                var item=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>(path);
                if(!item){item=ScriptableObject.CreateInstance<BuildingItemDefinition>();AssetDatabase.CreateAsset(item,path);}
                item.id=ids[i];item.displayNameKey="item."+item.id;item.itemType=i<2?"floating-tray":"swim-float";item.canCreateDirectly=true;item.tags=new[]{"water-surface"};item.prefab=prefab;
                catalog.Register(item);EditorUtility.SetDirty(item);
            }
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
    }
}
