using System;
using System.IO;
using System.Linq;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace CoralBayNext.Editor
{
    public static class HouseSetup
    {
        static string Source(string prefix){var paths=Directory.GetFiles("Assets/CoralBayNext/Art/SourcePrefabs/Houses",prefix+"-*.prefab");if(paths.Length!=1)throw new InvalidOperationException("找不到唯一的场景美术："+prefix);return paths[0].Replace('\\','/');}
        static void CopyArt(Transform source,Transform parent)
        {
            var go=new GameObject(source.name);go.transform.SetParent(parent,false);go.transform.localPosition=source.localPosition;go.transform.localRotation=source.localRotation;go.transform.localScale=source.localScale;
            var filter=source.GetComponent<MeshFilter>();var renderer=source.GetComponent<MeshRenderer>();if(filter&&renderer){go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;var copy=go.AddComponent<MeshRenderer>();copy.sharedMaterials=renderer.sharedMaterials;copy.shadowCastingMode=renderer.shadowCastingMode;}
            var box=source.GetComponent<BoxCollider>();if(box){var copy=go.AddComponent<BoxCollider>();copy.center=box.center;copy.size=box.size;copy.isTrigger=box.isTrigger;}
            var mesh=source.GetComponent<MeshCollider>();if(mesh){var copy=go.AddComponent<MeshCollider>();copy.sharedMesh=mesh.sharedMesh;copy.convex=mesh.convex;}
            foreach(Transform child in source)CopyArt(child,go.transform);
        }
        static void AddSource(string path,Transform parent){var loaded=PrefabUtility.LoadPrefabContents(path);try{CopyArt(loaded.transform,parent);}finally{PrefabUtility.UnloadPrefabContents(loaded);}}
        static void Box(Transform parent,string name,Vector3 pos,Vector3 size,Material material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=pos;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;
            var part=go.AddComponent<HouseVisualPart>();part.kind=HouseVisualPartKind.Wall;
            part.outwardNormal=name=="Left wall"||name=="Right wall"?new Vector3(Mathf.Sign(pos.x),0,0):new Vector3(0,0,Mathf.Sign(pos.z));
        }
        static GameObject CreateHousePrefab()
        {
            const string path="Assets/CoralBayNext/Prefabs/SeaHouse.prefab";var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var root=new GameObject("Sea House");var foundation=new GameObject("HouseBase");foundation.transform.SetParent(root.transform,false);AddSource(Source("00"),foundation.transform);
            var wall=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath("d4e27d28e7464af09c4c9c1bc2ca0091"));
            var frame=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath("ff5adb0cb1d6228489bb852de6e77896"));
            var floor=new GameObject("HouseFloor 0");floor.transform.SetParent(root.transform,false);const float bottom=.24f,h=3f;
            floor.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Storey;
            Box(floor.transform,"Back wall",new Vector3(0,bottom+h/2,2.7f),new Vector3(6,h,.16f),wall);
            Box(floor.transform,"Left wall",new Vector3(-3,bottom+h/2,0),new Vector3(.16f,h,5.4f),wall);
            Box(floor.transform,"Right wall",new Vector3(3,bottom+h/2,0),new Vector3(.16f,h,5.4f),wall);
            Box(floor.transform,"Front left",new Vector3(-2.15f,bottom+h/2,-2.7f),new Vector3(1.7f,h,.16f),wall);
            Box(floor.transform,"Front right",new Vector3(2.15f,bottom+h/2,-2.7f),new Vector3(1.7f,h,.16f),wall);
            Box(floor.transform,"Front header",new Vector3(0,bottom+2.65f,-2.7f),new Vector3(2.6f,.7f,.16f),wall);
            Box(floor.transform,"Door frame left",new Vector3(-1.27f,bottom+1.15f,-2.7f),new Vector3(.08f,2.3f,.2f),frame);
            Box(floor.transform,"Door frame right",new Vector3(1.27f,bottom+1.15f,-2.7f),new Vector3(.08f,2.3f,.2f),frame);
            var roof=new GameObject("HouseRoof");roof.transform.SetParent(root.transform,false);roof.transform.localPosition=new Vector3(0,bottom+h,0);AddSource(Source("15"),roof.transform);
            roof.AddComponent<HouseVisualPart>().kind=HouseVisualPartKind.Roof;
            var result=PrefabUtility.SaveAsPrefabAsset(root,path);UnityEngine.Object.DestroyImmediate(root);return result;
        }
        public static void Install()
        {
            var flow=UnityEngine.Object.FindFirstObjectByType<ArrivalFlow>();if(!flow)throw new InvalidOperationException("请打开 Arrival 场景。");var editor=flow.islandController.world.buildingEditor;
            const string definitionPath="Assets/CoralBayNext/Runtime/SpecialItems/SeaHouse/sea-house.asset";var definition=AssetDatabase.LoadAssetAtPath<HouseDefinition>(definitionPath);
            if(!definition){definition=ScriptableObject.CreateInstance<HouseDefinition>();AssetDatabase.CreateAsset(definition,definitionPath);}CreateHousePrefab();definition.foundation=AssetDatabase.LoadAssetAtPath<BuildingItemDefinition>("Assets/CoralBayNext/Runtime/SpecialItems/SeaPlatform/sea-platform.asset");
            if (!definition.defaultBlock) definition.defaultBlock=AssetDatabase.LoadAssetAtPath<HouseBlockDefinition>("Assets/CoralBayNext/Runtime/SpecialItems/HouseBlockCone/house-block-cone.asset");
            definition.contentPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/HouseContent.prefab");definition.tags=new[]{"water","house",WalkLandmark.Residence};definition.assembly=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/CoralBayNext/Data/SeaHouseAssembly.json");EditorUtility.SetDirty(definition);editor.catalog.Register(definition);EditorUtility.SetDirty(editor.catalog);editor.GetComponent<HouseBuildingHandler>().houseDefinition=definition;
            var nav=editor.GetComponent<HouseFloorNavigation>();if(!nav)nav=editor.gameObject.AddComponent<HouseFloorNavigation>();nav.owner=editor;editor.GetComponent<HouseBuildingHandler>().houseNavigation=nav;EditorUtility.SetDirty(nav);
            definition.editorUIPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/UI/sea-houseEditorUI.prefab").GetComponent<SpecialEditorUIView>();
            EditorUtility.SetDirty(definition);EditorUtility.SetDirty(editor);EditorSceneManager.SaveScene(flow.gameObject.scene);AssetDatabase.SaveAssets();
        }
    }
}

