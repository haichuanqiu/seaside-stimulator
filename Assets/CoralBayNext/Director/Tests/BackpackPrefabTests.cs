using System.Linq;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class BackpackPrefabTests
    {
        [Test]
        public void InventoryAndQuickSlotsAreBoundBeforeEnteringWalkMode()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoralBayNext/Prefabs/UI/WalkBackpack.prefab");
            var backpack = prefab.GetComponentInChildren<WalkBackpack>(true);
            using var data = new SerializedObject(backpack);
            var grid = data.FindProperty("storage");
            var belt = data.FindProperty("beltCells");
            Assert.AreEqual(21, grid.arraySize);
            Assert.AreEqual(data.FindProperty("quickSlots").arraySize, belt.arraySize);
            Assert.AreEqual(belt.arraySize, data.FindProperty("hotbarHands").arraySize);
            foreach (var cells in new[] { grid, belt })
            {
                var buttons = Enumerable.Range(0, cells.arraySize).Select(i =>
                {
                    var cell = cells.GetArrayElementAtIndex(i);
                    Assert.IsNotNull(cell.FindPropertyRelative("name").objectReferenceValue);
                    Assert.IsNotNull(cell.FindPropertyRelative("image").objectReferenceValue);
                    var button = (Component)cell.FindPropertyRelative("button").objectReferenceValue;
                    if (cells == grid) Assert.IsNotNull(button.GetComponent<BagGridDrag>());
                    else Assert.IsNotNull(cell.FindPropertyRelative("hand").objectReferenceValue);
                    return button;
                });
                Assert.AreEqual(cells.arraySize, buttons.Distinct().Count());
            }
        }
    }
}
