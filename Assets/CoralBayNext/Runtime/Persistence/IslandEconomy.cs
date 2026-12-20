using System;
using System.IO;
using CoralBayNext.Simulation;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Unity serialization is confined to the save boundary.
    public sealed class IslandEconomy : ResortLedger
    {
        readonly string path;

        public IslandEconomy(string savePath, long initialWallet, DateTime now) : base(initialWallet, now)
        {
            path = savePath;
            if (File.Exists(path)) Restore(File.ReadAllText(path));
        }

        public string Capture() => JsonUtility.ToJson(StateForSave(), true);
        public void Restore(string json) => LoadState(JsonUtility.FromJson<State>(json));
        public void Save() => IslandSaveSlot.WriteAtomic(path, Capture());
    }
}
