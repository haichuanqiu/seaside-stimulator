using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Seaside {
// Keeps the design/editor camera readable at a long distance without changing
// the Walk In shadow profile. The URP asset is changed in memory only.
public partial class ResortEditor {
 const float EditorShadowDistance = 240f;
 const int EditorShadowMapResolution = 1024;
 const int EditorShadowCascades = 2;
 const float WalkShadowDistance = 50f;
 const int WalkShadowMapResolution = 2048;
 const int WalkShadowCascades = 4;
 bool shadowProfileApplied;
 bool shadowProfileWalk;

 void ApplyShadowProfile(){
  var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
  if(!pipeline)return;
  bool walk=walkMode;
  if(shadowProfileApplied&&shadowProfileWalk==walk)return;
  pipeline.shadowDistance=walk?WalkShadowDistance:EditorShadowDistance;
  pipeline.mainLightShadowmapResolution=walk?WalkShadowMapResolution:EditorShadowMapResolution;
  pipeline.shadowCascadeCount=walk?WalkShadowCascades:EditorShadowCascades;
  shadowProfileWalk=walk;
  shadowProfileApplied=true;
 }
}
}
