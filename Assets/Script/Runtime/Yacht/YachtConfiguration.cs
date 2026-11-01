using System;
using UnityEngine;
namespace Seaside {
[CreateAssetMenu(menuName="Coral Atelier/Yacht configuration")]
public sealed class YachtConfiguration:ScriptableObject {
 public GameObject vesselPrefab,marinaPrefab;
 public ResortEditor.Item marinaDefinition=>ResortContentLibrary.Current.DefaultItem(34);
 public ResortEditor.Item vesselDefinition=>ResortContentLibrary.Current.DefaultItem(35);
 public TextAsset routePresetFile;
 public ResortEditor.YachtRoute routePreset=>JsonUtility.FromJson<ResortEditor.YachtRoute>(routePresetFile.text);
 static YachtConfiguration current;
 public static YachtConfiguration Current {get{if(!current)current=Resources.Load<YachtConfiguration>("Resort/YachtConfiguration");if(!current)throw new InvalidOperationException("Missing YachtConfiguration asset");return current;}}
 public static T Copy<T>(T value)=>JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
 public Vector3 DefaultHome=>Matrix4x4.TRS(marinaDefinition.position,Quaternion.Euler(0,marinaDefinition.rotation,0),marinaDefinition.planarScale==Vector2.zero?Vector3.one*marinaDefinition.scale:new Vector3(marinaDefinition.planarScale.x,1,marinaDefinition.planarScale.y)*marinaDefinition.scale).MultiplyPoint3x4(marinaPrefab.transform.Find("Berth").localPosition);
 public GameObject CreateVessel(){var go=Instantiate(vesselPrefab);go.name=vesselPrefab.name;return go;}
 public GameObject CreateMarina(){var go=Instantiate(marinaPrefab);go.name=marinaPrefab.name;return go;}
}
}
