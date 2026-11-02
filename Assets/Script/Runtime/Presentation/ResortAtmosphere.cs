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
  var swimmer=walkMode&&walkSwimming&&walkBody?walkBody.transform.position:new Vector3(0,-20000,0);
  Shader.SetGlobalVector("_SeasideSwimmer",new Vector4(swimmer.x,swimmer.y,swimmer.z,walkSwimming?1:0));
  var vessel=yacht?yacht.transform.position:new Vector3(0,-20000,0);
  Shader.SetGlobalVector("_SeasideYacht",new Vector4(vessel.x,vessel.y,vessel.z,yachtSailing?1:0));
 }
}
}
