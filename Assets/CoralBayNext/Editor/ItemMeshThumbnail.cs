using System.IO;
using UnityEditor;
using UnityEngine;

namespace CoralBayNext.Editor
{
    static class ItemMeshThumbnail
    {
        internal static Sprite Bake(string id, Mesh mesh, params Material[] materials)
        {
            const int size=256;
            var preview=new PreviewRenderUtility();
            var image=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var old=RenderTexture.active;
            string path="Assets/CoralBayNext/Art/UI/ItemThumbnails/"+id+".png";
            var scaled=RenderTexture.GetTemporary(size,size,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            try
            {
                preview.BeginPreview(new Rect(0,0,size,size),GUIStyle.none);
                var camera=preview.camera;
                camera.orthographic=true;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=Color.clear;
                var rotation=Quaternion.Euler(17,-35,0);
                var projected=new Bounds(Vector3.zero,Vector3.zero);
                foreach(var v in mesh.vertices) projected.Encapsulate(Quaternion.Inverse(rotation)*v);
                camera.orthographicSize=Mathf.Max(projected.extents.x,projected.extents.y)*1.08f;
                camera.transform.SetPositionAndRotation(rotation*(projected.center+Vector3.back*14),rotation);
                camera.nearClipPlane=.05f;
                camera.farClipPlane=32;
                preview.lights[0].intensity=1.35f;
                preview.lights[0].transform.rotation=Quaternion.Euler(48,-48,0);
                preview.ambientColor=Color.gray;
                for(int i=0;i<mesh.subMeshCount;i++)preview.DrawMesh(mesh,Matrix4x4.identity,materials[i],i);
                preview.Render(true);
                // Editor previews use physical pixels, including the display's DPI scale.
                Graphics.Blit(preview.EndPreview(),scaled);
                RenderTexture.active=scaled;
                image.ReadPixels(new Rect(0,0,size,size),0,0);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(scaled);
                preview.Cleanup();
                Object.DestroyImmediate(image);
            }
            AssetDatabase.ImportAsset(path);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled=false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

    }
}
