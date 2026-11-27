using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Holds only notebook data. The layout owns item state and reconstructs its own GameObjects.
    public sealed class InspirationSave
    {
        [Serializable] public sealed class Capture
        {
            public string inspirationId, photoFile, itemId;
            public Vector3 cameraPosition;
            public Quaternion cameraRotation;
        }
        [Serializable] sealed class Document
        {
            public List<string> completed = new();
            public List<Capture> captures = new();
        }

        const string Folder = "Inspiration";
        readonly string path, photos;
        Document current;
        public InspirationSave(string islandId)
        {
            var id = Uri.EscapeDataString(islandId);
            path = Path.Combine(IslandSaveSlot.Root, Folder, id + ".json");
            photos = Path.Combine(IslandSaveSlot.Root, "InspirationPhotos", id);
            current = File.Exists(path) ? JsonUtility.FromJson<Document>(File.ReadAllText(path)) : new Document();
            if (current?.completed == null) throw new InvalidDataException("Invalid inspiration save.");
            current.captures ??= new List<Capture>();
        }

        public Capture Latest(string id) => current.captures.Find(c => c.inspirationId == id);
        public bool IsCompleted(string id) => current.completed.Contains(id);

        public void Confirm(string id, Texture2D photo, Pose camera, IslandItemPlacement? placement, IIslandItemWriter items)
        {
            var capture = new Capture { inspirationId = id, cameraPosition = camera.position, cameraRotation = camera.rotation,
                photoFile = Guid.NewGuid().ToString("N") + ".png", itemId = Latest(id)?.itemId };
            if (placement.HasValue && string.IsNullOrEmpty(capture.itemId)) capture.itemId = Guid.NewGuid().ToString("N");
            var next = new Document { completed = new List<string>(current.completed),
                captures = current.captures.FindAll(c => c.inspirationId != id) };
            if (!next.completed.Contains(id)) next.completed.Add(id);
            next.captures.Add(capture);
            var json = JsonUtility.ToJson(next, true);
            Directory.CreateDirectory(photos);
            // Publish the immutable picture before the manifest. An interrupted joint commit can then replay both records.
            var bytes = photo.EncodeToPNG();
            using (var stream = new FileStream(Path.Combine(photos,capture.photoFile),FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                stream.Write(bytes,0,bytes.Length);
                stream.Flush(true);
            }
            if (placement.HasValue)
                items.SaveItem(capture.itemId, placement.Value, new IslandSaveAttachment { folder = Folder, json = json });
            else IslandSaveSlot.WriteAtomic(path,json);
            current = next;
        }

        internal Texture2D LoadPhotograph(string id)
        {
            var file = Latest(id)?.photoFile;
            if (string.IsNullOrEmpty(file)) return null;
            var picture = Path.Combine(photos, file);
            if (!File.Exists(picture)) return null;
            var texture = new Texture2D(2,2,TextureFormat.RGBA32,false);
            try { if (texture.LoadImage(File.ReadAllBytes(picture),true)) return texture; }
            catch (IOException e) { Debug.LogWarning(e.Message); }
            UnityEngine.Object.Destroy(texture);
            return null;
        }
    }
}
