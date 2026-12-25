using System;
using System.Collections.Generic;
using System.IO;
using PearlTide.Presentation;
using UnityEngine;

namespace PearlTide.Director
{
    [Serializable]
    public sealed class ArrivalChapter
    {
        const string Filename="ArrivalChapter.json";
        public List<string> readPages=new List<string>();

        public static ArrivalChapter Load()
        {
            var path=Path.Combine(IslandSaveSlot.Root,Filename);
            if(!File.Exists(path))return new ArrivalChapter();
            var chapter=JsonUtility.FromJson<ArrivalChapter>(File.ReadAllText(path));
            if(chapter==null || chapter.readPages==null)
                throw new InvalidDataException(GameText.Get("ArrivalChapter.Load.message"));
            return chapter;
        }
        public void Save()=>IslandSaveSlot.WriteJson(Filename,JsonUtility.ToJson(this,true));
    }
}
