using System.IO;
using UnityEngine;

namespace PearlTide.Life
{
    internal sealed class PassportFile
    {
        readonly string path;

        internal PassportFile(string folder)
        {
            Directory.CreateDirectory(folder);
            path = Path.Combine(folder, "passport.json");
        }

        internal bool Exists => File.Exists(path);
        internal Passport Read() => JsonUtility.FromJson<Passport>(File.ReadAllText(path));

        internal void Write(Passport book)
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(book, true));
            if (Exists) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
    }
}
