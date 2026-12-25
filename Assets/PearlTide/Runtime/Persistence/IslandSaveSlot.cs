using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace PearlTide.Presentation
{
    public static class IslandSaveSlot
    {
        static string slot = "";
        public static string CurrentName => slot;
        const string SaveSet = "estates-v1";
        public static string Root => Path.Combine(Application.persistentDataPath, "PearlTide", "Holidays", slot);
        public static string ConstructionRoot => Path.Combine(Application.persistentDataPath, "PearlTide", SaveSet, slot);
        public static string PreferenceKey(string key) => "PearlTide." + slot + "." + key;

        public static void Select(string name)
        {
            foreach (char c in name)
                if (!char.IsLetterOrDigit(c) && c != '-') throw new ArgumentException(nameof(name));
            slot = name;
        }

        public static void WriteJson(string filename, string contents) =>
            WriteAtomic(Path.Combine(Root, filename), contents);

        public static void WriteAtomic(string path,string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp=path+".tmp";
            try
            {
                using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    var bytes=Encoding.UTF8.GetBytes(text);
                    stream.Write(bytes,0,bytes.Length);
                    stream.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,path+".bak");
                else File.Move(temp,path);
            }
            finally { if(File.Exists(temp))File.Delete(temp); }
        }
    }
}
