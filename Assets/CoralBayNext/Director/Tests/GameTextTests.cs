using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CoralBayNext.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Director.Tests
{
    public sealed class GameTextTests
    {
        const string Root = "Assets/CoralBayNext";

        [Test]
        public void PrefabsAndArrivalSceneKeepCopyInTextAssets()
        {
            // Check serialized fields, including inactive controls and nested prefab overrides.
            var paths = new List<string>(Directory.GetFiles(Root, "*.prefab", SearchOption.AllDirectories));
            paths.Add(Root + "/Scenes/CoralBayNext_Arrival.unity");
            var text = new Regex(@"^\s*m_[Tt]ext:\s*(.*)$");
            var key = new Regex(@"^\s*(?:displayName|description|title|chartNote|caption|roofSlotName|seatName|requiredText|excludedText|placeHint|selectHint|addHint|editHint|hours|legend)Key:\s*(\S+)$");
            paths.AddRange(Directory.GetFiles(Root, "*.asset", SearchOption.AllDirectories));
            foreach (string path in paths)
            {
                bool textOverride = false;
                bool gameLabel = false;
                foreach (string line in File.ReadLines(path))
                {
                    if (line.StartsWith("---", StringComparison.Ordinal)) gameLabel = false;
                    if (line.Contains("m_EditorClassIdentifier:") && line.EndsWith(typeof(GameLabel).FullName, StringComparison.Ordinal))
                        gameLabel = true;
                    if (gameLabel && line.StartsWith("  key:", StringComparison.Ordinal))
                    {
                        string labelKey = line.Substring(6).Trim();
                        Assert.IsTrue(GameText.Contains(labelKey), path + " / " + labelKey);
                    }
                    if (textOverride || line.Contains("m_Text:") || line.Contains("m_text:"))
                    {
                        var match = text.Match(line);
                        if (!match.Success && !textOverride) continue;
                        string value = match.Success ? match.Groups[1].Value : line.Substring(line.IndexOf(':') + 1).Trim();
                        if (value.Length != 0 && value != "''" && value != "\"\"")
                            Assert.Fail($"Inline UI text in {path}: {line}");
                    }
                    textOverride = line.TrimEnd().EndsWith("propertyPath: m_Text", StringComparison.OrdinalIgnoreCase);
                    if (!line.Contains("Key:")) continue;
                    var entry = key.Match(line);
                    if (!entry.Success) continue;
                    string id = entry.Groups[1].Value;
                    Assert.IsTrue(GameText.Contains(id), path + " / " + id);
                }
            }
        }

        [Test]
        public void CatalogEntriesHaveNamesAndDistinctBoardwalks()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BuildingItemCatalog>(Root + "/Data/BuildingItemCatalog.asset");
            foreach (var item in catalog.items)
            {
                Assert.IsTrue(GameText.Contains(item.displayNameKey), item.id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.displayName), item.id);
            }
            var rail = catalog.FindDefinition("boardwalk");
            var open = catalog.FindDefinition("boardwalk-open");
            Assert.AreNotEqual(rail.displayName, open.displayName);
        }
    }
}
