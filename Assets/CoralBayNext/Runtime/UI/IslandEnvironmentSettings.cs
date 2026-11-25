using System;
using System.IO;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [Serializable]
    public struct IslandEnvironmentSettings
    {
        [Tooltip("World-space wind direction on the X/Z plane.")]
        public Vector2 windDirection;
        [Range(0, 2)] public float windStrength;
        [Range(0, 2)] public float windSpeed;
        [Range(0, 2)] public float waveHeight;
        [Range(0, 2)] public float waveSpeed;

        public static IslandEnvironmentSettings Tropical => new IslandEnvironmentSettings
        {
            windDirection = new Vector2(.92f, .392f), windStrength = 1, windSpeed = 1,
            waveHeight = 1, waveSpeed = 1
        };

        internal IslandEnvironmentSettings Validated()
        {
            if (!float.IsFinite(windDirection.x) || !float.IsFinite(windDirection.y) ||
                !float.IsFinite(windStrength) || !float.IsFinite(windSpeed) ||
                !float.IsFinite(waveHeight) || !float.IsFinite(waveSpeed))
                throw new ArgumentException("Island environment parameters must be finite.");
            windDirection = windDirection.normalized;
            if (windDirection == Vector2.zero) windDirection = Tropical.windDirection.normalized;
            windStrength = Mathf.Clamp(windStrength, 0, 2);
            windSpeed = Mathf.Clamp(windSpeed, 0, 2);
            waveHeight = Mathf.Clamp(waveHeight, 0, 2);
            waveSpeed = Mathf.Clamp(waveSpeed, 0, 2);
            return this;
        }

        static string FileName(string id) => Path.Combine("Environment", Uri.EscapeDataString(id) + ".json");

        internal static IslandEnvironmentSettings Load(ArrivalIslandDefinition island)
        {
            var path = Path.Combine(IslandSaveSlot.Root, FileName(island.islandId));
            return (File.Exists(path) ? JsonUtility.FromJson<IslandEnvironmentSettings>(File.ReadAllText(path))
                : island.environmentSettings).Validated();
        }

        internal void Save(string id) => IslandSaveSlot.WriteJson(FileName(id), JsonUtility.ToJson(this, true));
    }

    public interface IIslandEnvironmentConsumer
    {
        void ApplyEnvironment(IslandEnvironmentSettings settings);
    }
}
