using UnityEngine;
namespace PearlTide.Seaside {
// TextMesh's default font shader draws through walls. Keep its atlas, but depth-test the text.
[UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "Seaside", sourceAssembly: "Assembly-CSharp", sourceClassName: "WorldTextDepth")]
[RequireComponent(typeof(TextMesh),typeof(MeshRenderer))]
public sealed class WorldTextDepth:MonoBehaviour {
 Material material,source;TextMesh text;MeshRenderer meshRenderer;
 public static void Apply(TextMesh text){if(!text.GetComponent<WorldTextDepth>())text.gameObject.AddComponent<WorldTextDepth>();}
 void OnEnable(){text=GetComponent<TextMesh>();meshRenderer=GetComponent<MeshRenderer>();Font.textureRebuilt+=RefreshFont;RefreshMaterial();}
 void RefreshFont(Font font){if(!text||!text.font||text.font==font)RefreshMaterial();}
 void RefreshMaterial(){
  if(!meshRenderer)return;
  if(!material){source=meshRenderer.sharedMaterial;var shader=Shader.Find("PearlTide/Seaside/WorldTextDepth");if(!shader)return;material=new Material(shader){name="World text · depth tested"};}
  var fontMaterial=text.font?text.font.material:source;
  if(fontMaterial)material.mainTexture=fontMaterial.mainTexture;
  meshRenderer.sharedMaterial=material;meshRenderer.sortingOrder=0;
 }
 void OnDisable(){Font.textureRebuilt-=RefreshFont;}
 void OnDestroy(){if(material)Destroy(material);}
}
}
