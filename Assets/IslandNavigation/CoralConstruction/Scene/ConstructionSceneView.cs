using System;
using System.Collections.Generic;
using CoralConstruction.Core;
using UnityEngine;

namespace CoralConstruction.Scene {
 // A replaceable projection of the document; the document never stores GameObjects.
 public sealed class ConstructionSceneView : MonoBehaviour {
  [SerializeField] ConstructionCatalog catalog;
  readonly Dictionary<string,Transform> instances=new Dictionary<string,Transform>(StringComparer.Ordinal);
  readonly Dictionary<string,string> assets=new Dictionary<string,string>(StringComparer.Ordinal);
  readonly Dictionary<string,GameObject> visuals=new Dictionary<string,GameObject>(StringComparer.Ordinal);
  ConstructionDocument document;
  public event Action<string> MissingAsset;
  public event Action<string,bool> EndpointClicked;
  public ConstructionCatalog Catalog=>catalog;
  public bool TryGetView(string id,out Transform view)=>instances.TryGetValue(id ?? "",out view) && view;
  public void Bind(ConstructionDocument value,ConstructionCatalog definitions){Unbind();document=value;catalog=definitions;if(document==null)return;document.Changed+=Refresh;Refresh();}
  public void Unbind(){if(document!=null)document.Changed-=Refresh;document=null;foreach(var item in instances.Values)if(item)DestroyView(item.gameObject);instances.Clear();assets.Clear();visuals.Clear();}
  public void Refresh(){
   if(document==null)return;var all=document.All();var valid=new HashSet<string>(StringComparer.Ordinal);foreach(var node in all)valid.Add(node.Id);
   // Detach surviving nodes before removing parents, including after reparenting.
   foreach(var pair in instances)if(pair.Value && valid.Contains(pair.Key))pair.Value.SetParent(transform,false);
   var removed=new List<string>();foreach(var pair in instances)if(!valid.Contains(pair.Key) || !pair.Value)removed.Add(pair.Key);
   foreach(var id in removed){if(instances[id])DestroyView(instances[id].gameObject);instances.Remove(id);assets.Remove(id);visuals.Remove(id);}
   foreach(var node in all){
    if(!instances.TryGetValue(node.Id,out var view)){var go=new GameObject(node.Name);view=go.transform;view.SetParent(transform,false);instances[node.Id]=view;assets[node.Id]=node.AssetId;CreateVisual(node.Id,view,node.AssetId);}
    else if(assets[node.Id]!=node.AssetId){DestroyVisual(node.Id);assets[node.Id]=node.AssetId;CreateVisual(node.Id,view,node.AssetId);}
   }
   foreach(var node in all){var view=instances[node.Id];view.SetParent(node.ParentId==null?transform:instances[node.ParentId],false);view.name=node.Name;view.localPosition=node.LocalPosition;view.localRotation=node.LocalRotation;view.localScale=node.LocalScale;}
   foreach(var node in all){if(node.Kind!=NodeKind.Path)continue;var endpoints=instances[node.Id].GetComponentInChildren<ConstructionPathEndpoints>(true);if(!endpoints)continue;Follow(endpoints,true,node.StartHouseId);Follow(endpoints,false,node.EndHouseId);}
  }
  void Follow(ConstructionPathEndpoints path,bool start,string houseId){if(string.IsNullOrEmpty(houseId) || !instances.TryGetValue(houseId,out var view) || !view)return;var entrance=view.GetComponentInChildren<HouseEntrance>(true);if(entrance && entrance.Anchor)path.Move(start,entrance.Anchor.position);}
  public void RefreshItem(string assetId){if(document==null || string.IsNullOrEmpty(assetId))return;var ids=new List<string>();foreach(var entry in assets)if(entry.Value==assetId)ids.Add(entry.Key);foreach(var id in ids){if(!instances.TryGetValue(id,out var view) || !view)continue;DestroyVisual(id);CreateVisual(id,view,assetId);}if(ids.Count>0)Refresh();}
  void DestroyVisual(string id){if(visuals.TryGetValue(id,out var visual) && visual){visual.SetActive(false);visual.transform.SetParent(null,false);DestroyView(visual);}visuals.Remove(id);}
  void CreateVisual(string id,Transform parent,string assetId){if(string.IsNullOrEmpty(assetId))return;if(catalog && catalog.TryGet(assetId,out var prefab)){var visual=Instantiate(prefab,parent,false);visual.name="Visual";visuals[id]=visual;foreach(var handle in visual.GetComponentsInChildren<ConstructionEndpointHandle>(true))handle.Bind(first=>EndpointClicked?.Invoke(id,first));}else MissingAsset?.Invoke(assetId);}
  static void DestroyView(GameObject go){if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);}
  void OnDestroy(){Unbind();}
 }
}
