using System;
using System.IO;
using UnityEngine;
using System.Collections.Generic;

namespace PearlResort
{
    internal sealed class IslandAlbum : IDisposable
    {
        readonly IslandPlay game;
        readonly Dictionary<string,Texture2D> images=new();
        public IslandAlbum(IslandPlay game)=>this.game=game;
        public Texture2D Thumbnail(PearlTide.Presentation.ShorePicture source)
        {
            if(images.TryGetValue(source.key,out var cached))return cached;
            var texture=source.load();
            if(!texture)return null;
            var original=RenderTexture.active;
            int w=Mathf.Min(texture.width,640),h=Mathf.Max(1,w*texture.height/texture.width);
            var target=RenderTexture.GetTemporary(w,h,0);
            try
            {
                Graphics.Blit(texture,target);
                RenderTexture.active=target;
                var copy=new Texture2D(w,h,TextureFormat.RGB24,false);
                copy.ReadPixels(new Rect(0,0,w,h),0,0);
                copy.Apply(false,true);
                return images[source.key]=copy;
            }
            finally
            {
                RenderTexture.active=original;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(texture);
            }
        }
        public Texture2D Load(string id)
        {
            if(id==null)return null;
            if(images.TryGetValue(id,out var image))return image;
            if(!Guid.TryParseExact(id,"N",out _))return null;
            if(game.AlbumFolder==null)return null;
            var path=Path.Combine(game.AlbumFolder,id+".jpg");
            if(!File.Exists(path))return null;
            image=new Texture2D(2,2);
            try { if(image.LoadImage(File.ReadAllBytes(path),true))return images[id]=image; }
            catch(IOException e){Debug.LogWarning(e.Message);}
            UnityEngine.Object.Destroy(image);
            return null;
        }

        public bool Capture(string visit=null)
        {
            var state=game.data.season;
            // Keep enough room for each inspiration plus the original free album.
            if(state.photos.Count>=20+state.shots.Count && (visit==null || state.shots.Exists(s=>s.visit==visit)))return false;
            var id=Guid.NewGuid().ToString("N");
            var original=RenderTexture.active;
            int w=Mathf.Min(768,Screen.width),h=Mathf.Max(1,w*Screen.height/Screen.width);
            var preview=new Texture2D(w,h,TextureFormat.RGB24,false);
            var frame=RenderTexture.GetTemporary(Screen.width,Screen.height,0);
            var small=RenderTexture.GetTemporary(w,h,0);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(frame);
                Graphics.Blit(frame,small);
                RenderTexture.active=small;
                preview.ReadPixels(new Rect(0,0,w,h),0,0);
                preview.Apply();
                if(game.AlbumFolder!=null)
                {
                    Directory.CreateDirectory(game.AlbumFolder);
                    File.WriteAllBytes(Path.Combine(game.AlbumFolder,id+".jpg"),preview.EncodeToJPG(86));
                }
                images.Add(id,preview);
                state.photos.Add(id);
                if(visit!=null)state.RecordShot(visit,id);
                return true;
            }
            catch(Exception e){Debug.LogWarning(e.Message);return false;}
            finally
            {
                RenderTexture.active=original;
                RenderTexture.ReleaseTemporary(small);
                RenderTexture.ReleaseTemporary(frame);
                if(!images.ContainsKey(id))UnityEngine.Object.Destroy(preview);
            }
        }

        public void Remove(string key)
        {
            var state=game.data.season;
            if(state.showcase.Contains(key) || !state.photos.Remove(key))return;
            state.shots.RemoveAll(s=>s.photo==key);
            game.Save();
            if(images.Remove(key,out var image))UnityEngine.Object.Destroy(image);
            if(game.AlbumFolder!=null && Guid.TryParseExact(key,"N",out _))
                try {File.Delete(Path.Combine(game.AlbumFolder,key+".jpg"));}
                catch(IOException e){Debug.LogWarning(e.Message);}
        }
        public void Dispose()
        {
            foreach(var image in images.Values)UnityEngine.Object.Destroy(image);
            images.Clear();
        }
    }
}
