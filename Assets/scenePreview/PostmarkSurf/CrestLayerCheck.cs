#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

namespace Postmark.Surf
{
    // Compare only the crest and spray at a fixed camera/time. No changes to
    // the rig, materials, scene or play state survive this render.
    internal static class CrestLayerCheck
    {
        [MenuItem("Tools/Postmark Surf/Compare crest layers",true)]
        static bool IsAvailable()=>SceneManager.GetActiveScene().path=="Assets/scenePreview/PostmarkSurf.unity";

        [MenuItem("Tools/Postmark Surf/Compare crest layers")]
        internal static void Compare()
        {
            if (!IsAvailable()) return;
            var rig=Object.FindFirstObjectByType<SurfSession>();
            if(!rig || !rig.airborne || !rig.view) return;
            var renderer=rig.airborne;
            var material=renderer.sharedMaterial;
            if(!material || !material.HasProperty("_RollerDensity") || ShaderUtil.ShaderHasError(material.shader))
            {
                Debug.LogError("Check the Postmark breaker spray shader before comparing layers.");
                return;
            }
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            if(!mesh || !mesh.isReadable ||
               !System.Array.Exists(mesh.vertices,v=>v.y==SurfSheetImporter.CrownKind))
            {
                Debug.LogError("Reimport Shelf.surfgrid before comparing crest layers.");
                return;
            }
            var cam=rig.view;
            var active=RenderTexture.active;
            var previous=cam.targetTexture;
            var original=new MaterialPropertyBlock();
            var test=new MaterialPropertyBlock();
            renderer.GetPropertyBlock(original);
            var buffer=RenderTexture.GetTemporary(1024,576,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var pixels=new Texture2D(buffer.width,buffer.height,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=buffer;
                void Capture(string name,float drops,float impact)
                {
                    renderer.GetPropertyBlock(test);
                    test.SetFloat("_RollerDensity",impact*material.GetFloat("_RollerDensity"));
                    test.SetFloat("_DropDensity",drops*material.GetFloat("_DropDensity"));
                    renderer.SetPropertyBlock(test);
                    cam.Render();
                    RenderTexture.active=buffer;
                    pixels.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0);
                    pixels.Apply();
                    System.IO.File.WriteAllBytes("Temp/PostmarkCrest-"+name+".png",pixels.EncodeToPNG());
                }
                Capture("foam",0,0);
                Capture("drops",1,0);
                Capture("impact",0,1);
                Capture("all",1,1);
                Debug.Log("Saved crest foam with different spray layers in Temp/PostmarkCrest-*.png",rig);
            }
            finally
            {
                renderer.SetPropertyBlock(original.isEmpty ? null : original);
                cam.targetTexture=previous;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(buffer);
                Object.DestroyImmediate(pixels);
            }
        }
    }
}
#endif
