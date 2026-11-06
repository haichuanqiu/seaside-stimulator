using System;
using UnityEngine;
namespace Seaside {
public sealed class ItemLightController : ItemController {
 public override int EditorOrder=>0;
 public override void BeforeSave(ResortEditor.Item item){item.properties?.values?.RemoveAll(value=>value!=null&&value.key=="light.range");}
 public override void DrawEditor(ItemEditorContext editor){float range=Range;float next=editor.Slider("照明范围",range,.1f,20," m");if(Mathf.Abs(next-range)>.0001f)editor.Change(()=>SetRange(next));float intensity=Intensity;float nextIntensity=editor.Slider("灯光亮度",intensity,0,20);if(Mathf.Abs(nextIntensity-intensity)>.0001f)editor.Change(()=>SetIntensity(nextIntensity));}
 [Serializable] sealed class State {public float range=3.5f,intensity=1f;public bool overrideIntensity;}
 [SerializeField] Light[] targets;
 bool overrideIntensity;float intensity=1f;
 Light[] Targets(){if(targets==null||targets.Length==0)targets=GetComponentsInChildren<Light>(true);return targets;}
 public float Range {get{foreach(var light in Targets())if(light)return light.range;return 3.5f;}}
 public float Intensity {get{foreach(var light in Targets())if(light)return light.intensity;return intensity;}}
 public void SetRange(float value){if(float.IsNaN(value)||float.IsInfinity(value)||value<=0)throw new ArgumentOutOfRangeException(nameof(value));foreach(var light in Targets())if(light)light.range=value;}
 public void SetIntensity(float value){if(float.IsNaN(value)||float.IsInfinity(value)||value<0)throw new ArgumentOutOfRangeException(nameof(value));overrideIntensity=true;intensity=value;foreach(var light in Targets())if(light)light.intensity=value;}
 public override string CaptureData()=>JsonUtility.ToJson(new State{range=Range,intensity=intensity,overrideIntensity=overrideIntensity});
 public override void RestoreData(string json){var state=JsonUtility.FromJson<State>(json);if(state==null||state.range<=0)throw new InvalidOperationException("灯光控制器数据无效");SetRange(state.range);overrideIntensity=false;if(state.overrideIntensity)SetIntensity(state.intensity);}
}
}
