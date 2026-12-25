using UnityEngine;

namespace PearlTide.IslandNavigation {
 public sealed class IslandAtmosphere : MonoBehaviour {
  public Material skybox;
  Material previousSkybox;
  Color previousAmbient;
  void OnEnable() {
   previousSkybox = RenderSettings.skybox; previousAmbient = RenderSettings.ambientLight;
   if (skybox) RenderSettings.skybox = skybox;
   RenderSettings.ambientLight = new Color(.63f, .76f, .76f);
  }
  void OnDisable() { RenderSettings.skybox = previousSkybox; RenderSettings.ambientLight = previousAmbient; }
 }
}
