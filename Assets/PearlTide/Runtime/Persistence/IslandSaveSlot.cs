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
        public static string FinishPreference => PreferenceKey("RecentHouseFinishes");
        public static string LastIslandPreference => PreferenceKey("PearlTide.LastIslandId");
        public static string PreferenceKey(string key) => "PearlTide." + slot + "." + key;

        public static void Select(string name)
        {
            foreach (char c in name)
                if (!char.IsLetterOrDigit(c) && c != '-') throw new ArgumentException(nameof(name));
            slot = name;
        }

        // Clear both halves of a named slot, including atomic backups and photos.
        // Stage both directories before removing either, so a failed move can be undone.
        public static void ClearCurrent()
        {
            if(string.IsNullOrEmpty(slot))throw new InvalidOperationException("未选择存档");
            var paths=new[]{Root,ConstructionRoot};
            string suffix=".reset-"+Guid.NewGuid().ToString("N");
            foreach(var path in paths)
            {
                var slotFolder=new DirectoryInfo(path);
                foreach(var folder in new[]{slotFolder,slotFolder.Parent,slotFolder.Parent.Parent})
                {
                    if(folder.Exists && (folder.Attributes & FileAttributes.ReparsePoint)!=0)
                        throw new IOException("存档路径包含目录链接");
                }
            }
            try
            {
                foreach(var path in paths)
                    if(Directory.Exists(path))Directory.Move(path,path+suffix);
            }
            catch
            {
                foreach(var path in paths)
                    if(Directory.Exists(path+suffix))Directory.Move(path+suffix,path);
                throw;
            }

            PlayerPrefs.DeleteKey(LastIslandPreference);
            PlayerPrefs.DeleteKey(FinishPreference);
            for(int i=0;i<5;i++)PlayerPrefs.DeleteKey(PreferenceKey("WalkBelt."+i));
            PlayerPrefs.Save();
            foreach(var path in paths)
            {
                if(!Directory.Exists(path+suffix))continue;
                try { Directory.Delete(path+suffix,true); }
                catch(Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("存档清理失败："+e.Message);
                }
            }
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
