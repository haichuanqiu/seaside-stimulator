using System;
using System.Collections.Generic;
using System.IO;
using CoralBayNext.Presentation;
using UnityEngine;

namespace CoralBayNext.Director
{
    [Serializable]
    public sealed class ArrivalChapter
    {
        const string Filename="ArrivalChapter.json";
        public enum Step { Letter, ChoosingIsland, Landfall, Notebook, Building }
        public Step step;
        public bool firstCottageBuilt, presetRevealShown;
        public string guidedPostcard, shortSlideId;
        public bool openedTools, expansionAnnounced;
        public List<string> readPages=new List<string>();

        public static ArrivalChapter Load()
        {
            var path=Path.Combine(IslandSaveSlot.Root,Filename);
            if(!File.Exists(path))return new ArrivalChapter();
            var chapter=JsonUtility.FromJson<ArrivalChapter>(File.ReadAllText(path));
            if(chapter==null || !Enum.IsDefined(typeof(Step),chapter.step) || chapter.readPages==null)
                throw new InvalidDataException(GameText.Get("ArrivalChapter.Load.message"));
            return chapter;
        }
        public void Save()=>IslandSaveSlot.WriteJson(Filename,JsonUtility.ToJson(this,true));
    }
}
