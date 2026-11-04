using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
// Adds an additive surface pass without replacing any original material.
public sealed class UnderwaterCaustics:MonoBehaviour {
 public Material overlay;
 readonly Dictionary<MeshRenderer,GameObject> passes=new Dictionary<MeshRenderer,GameObject>();
 readonly List<MeshRenderer> removed=new List<MeshRenderer>();
 float nextScan;
 void Update(){if(Time.unscaledTime<nextScan)return;nextScan=Time.unscaledTime+1;Scan();}
 void Scan(){
  if(!overlay)return;
  removed.Clear();foreach(var pair in passes)if(!pair.Key||!pair.Value){if(pair.Value)Destroy(pair.Value);removed.Add(pair.Key);}foreach(var key in removed)passes.Remove(key);
  foreach(var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)){
   if(!r||passes.ContainsKey(r)||r.GetComponent<CausticWaterLevel>()||r.GetComponentInParent<PlacementPreview>())continue;
   float waterLevel=PoolWater.At(r.bounds.center,out float poolLevel)?poolLevel:OceanWaves.SeaLevel;
   if(r.bounds.min.y>=waterLevel)continue;
   var materials=r.sharedMaterials;bool solid=materials.Length>0;foreach(var m in materials)if(!m||m.renderQueue>2500||m==overlay)solid=false;
   if(!solid)continue;var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
   var go=new GameObject("Underwater caustics overlay");go.transform.SetParent(r.transform,false);
   go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;var pass=go.AddComponent<MeshRenderer>();
   var materialsPerSubmesh=new Material[filter.sharedMesh.subMeshCount];for(int i=0;i<materialsPerSubmesh.Length;i++)materialsPerSubmesh[i]=overlay;pass.sharedMaterials=materialsPerSubmesh;
   pass.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;pass.receiveShadows=true;
   go.AddComponent<CausticWaterLevel>();
   passes[r]=go;
  }
 }
 void OnDisable(){foreach(var go in passes.Values)if(go){go.SetActive(false);Destroy(go);}passes.Clear();nextScan=0;}
}
public sealed class CausticWaterLevel:MonoBehaviour {
 Renderer target;MaterialPropertyBlock properties;
 void LateUpdate(){
  if(!target){target=GetComponent<Renderer>();properties=new MaterialPropertyBlock();}
  bool inPool=PoolWater.At(target.bounds.center,out float poolLevel);
  properties.SetFloat("_WaterLevel",inPool?poolLevel:OceanWaves.SeaLevel);
  properties.SetFloat("_SeaCaustics",inPool?0:1);
  target.SetPropertyBlock(properties);
 }
}
}
