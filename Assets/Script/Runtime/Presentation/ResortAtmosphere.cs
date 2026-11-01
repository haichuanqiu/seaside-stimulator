using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void UpdateDistanceFog(){
  // Offset the design camera's viewing distance so zooming out does not hide the map.
  float viewingDistance=walkMode?0:distance;
  RenderSettings.fog=true;
  RenderSettings.fogMode=FogMode.Linear;
  RenderSettings.fogColor=cam.backgroundColor;
  RenderSettings.fogStartDistance=viewingDistance+ResortContentLibrary.Current.Scene.settings.fogStart;
  RenderSettings.fogEndDistance=viewingDistance+ResortContentLibrary.Current.Scene.settings.fogEnd;
  Shader.SetGlobalVector("_SeasideDistanceFog",new Vector4(RenderSettings.fogStartDistance,RenderSettings.fogEndDistance,0,0));
 }
}
}
