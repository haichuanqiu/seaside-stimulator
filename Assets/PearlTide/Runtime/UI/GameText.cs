using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // Single UTF-8 TextAsset. Keep IDs stable when revising the copy.
    public static class GameText
    {
        static Dictionary<string, string> entries;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => entries = null;

        static Dictionary<string, string> Load()
        {
            var asset = Resources.Load<TextAsset>("PearlTide/GameText");
            if (!asset) throw new InvalidOperationException("Missing Resources/GameText.txt");
            var table = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in asset.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(row) || row.StartsWith("#", StringComparison.Ordinal)) continue;
                int split = row.IndexOf('\t');
                if (split <= 0) throw new FormatException("Invalid GameText row: " + row);
                table.Add(row.Substring(0, split), row.Substring(split + 1).TrimEnd('\r').Replace("\\n", "\n"));
            }
            return table;
        }

        public static bool Contains(string key) =>
            !string.IsNullOrEmpty(key) && (entries ??= Load()).ContainsKey(key);

        public static string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if ((entries ??= Load()).TryGetValue(key, out var value)) return value;
            Debug.LogError("Missing GameText key: " + key);
            return "[" + key + "]";
        }

        public static string Format(string key, params object[] values) => string.Format(Get(key), values);
    }
}
