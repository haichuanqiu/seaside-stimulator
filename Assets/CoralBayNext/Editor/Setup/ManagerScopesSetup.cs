using System;
using System.Collections.Generic;
using CoralBayNext.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace CoralBayNext.Editor
{
    public static class ManagerScopesSetup
    {
        [MenuItem("Tools/Coral Bay Next/Configure Manager Scopes")]
        public static void Install()
        {
            var flow=Object.FindFirstObjectByType<ArrivalFlow>(FindObjectsInactive.Include);
            if(!flow||!flow.islandController||!flow.islandWorld||!flow.islandWorld.buildingEditor)throw new InvalidOperationException("请先打开并配置 Arrival 场景。");
            var oldController=flow.islandController;var oldWorld=flow.islandWorld;var editor=oldWorld.buildingEditor;
            var oldInspiration=Object.FindFirstObjectByType<InspirationPanel>(FindObjectsInactive.Include);
            var oldWalk=Object.FindFirstObjectByType<IslandWalkMode>(FindObjectsInactive.Include);
            if(!oldInspiration||!oldWalk)throw new InvalidOperationException("缺少灵感或 Walk In 控制器。");
            var global=Root("Global Managers");var island=Root("Island Managers");
            var coordinatorObject=Child(global.transform,"Island Coordinator");
            var worldObject=Child(island.transform,"Island World");
            var inspirationObject=Child(island.transform,"Inspiration Manager");
            var walkObject=Child(island.transform,"Walk In Manager");
            var map=new Dictionary<Object,Object>();
            var controller=Move(oldController,coordinatorObject,map);
            var world=Move(oldWorld,worldObject,map);
            var panel=Move(oldInspiration,inspirationObject,map);
            Move(oldWalk,walkObject,map);
            editor.gameObject.name="Building Editor and Special Handlers";editor.transform.SetParent(island.transform,true);
            var scope=GetOrAdd<IslandScopeManager>(Child(island.transform,"Island Scope Coordinator"));
            var buildingState=GetOrAdd<IslandBuildingStateManager>(Child(island.transform,"Building State Manager"));
            var inspirationState=GetOrAdd<IslandInspirationStateManager>(inspirationObject);
            var economy=GetOrAdd<GlobalEconomyManager>(Child(global.transform,"Economy Manager"));
            foreach(var c in Object.FindObjectsByType<Component>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(!c||!c.gameObject.scene.IsValid())continue;var so=new SerializedObject(c);var p=so.GetIterator();bool changed=false;
                while(p.Next(true))if(p.propertyType==SerializedPropertyType.ObjectReference&&p.objectReferenceValue&&map.TryGetValue(p.objectReferenceValue,out var replacement)){p.objectReferenceValue=replacement;changed=true;}
                if(changed)so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach(var entry in map)Object.DestroyImmediate(entry.Key);
            controller.world=world;controller.islandScope=scope;world.buildingEditor=editor;
            scope.world=world;scope.buildings=buildingState;scope.inspirations=inspirationState;
            buildingState.editor=editor;
            var stateSettings=new SerializedObject(buildingState);
            stateSettings.FindProperty("globalEconomy").objectReferenceValue=economy;
            var catalogs=stateSettings.FindProperty("catalogs");
            var blockCatalog=AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>("Assets/CoralBayNext/Data/HouseBlockCatalog.asset");
            catalogs.arraySize=blockCatalog ? 2 : 1;
            catalogs.GetArrayElementAtIndex(0).objectReferenceValue=editor.catalog;
            if(blockCatalog)catalogs.GetArrayElementAtIndex(1).objectReferenceValue=blockCatalog;
            stateSettings.ApplyModifiedPropertiesWithoutUndo();
            var editorSettings=new SerializedObject(editor);
            editorSettings.FindProperty("islandState").objectReferenceValue=buildingState;
            editorSettings.ApplyModifiedPropertiesWithoutUndo();
            inspirationState.panel=panel;flow.globalEconomy=economy;
            EditorUtility.SetDirty(flow);EditorUtility.SetDirty(controller);EditorUtility.SetDirty(world);EditorUtility.SetDirty(scope);EditorUtility.SetDirty(buildingState);EditorUtility.SetDirty(inspirationState);
            EditorSceneManager.MarkSceneDirty(flow.gameObject.scene);EditorSceneManager.SaveScene(flow.gameObject.scene);
        }
        static GameObject Root(string name){var obj=GameObject.Find(name);return obj?obj:new GameObject(name);}
        static GameObject Child(Transform parent,string name){var child=parent.Find(name);if(child)return child.gameObject;var obj=new GameObject(name);obj.transform.SetParent(parent,false);return obj;}
        static T GetOrAdd<T>(GameObject obj) where T:Component {var component=obj.GetComponent<T>();return component?component:obj.AddComponent<T>();}
        static T Move<T>(T old,GameObject target,Dictionary<Object,Object> map) where T:Component
        {
            if(old.gameObject==target)return old;
            var result=GetOrAdd<T>(target);EditorUtility.CopySerialized(old,result);map.Add(old,result);return result;
        }
    }
}
