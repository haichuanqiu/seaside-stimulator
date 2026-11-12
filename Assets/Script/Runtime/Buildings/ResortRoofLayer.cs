using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 const int RoofStoreyId=BuildingData.RoofStoreyId;
 // The roof is a derived layer, so older layouts gain it without duplicating
 // rooms, moving furniture, or accumulating empty storeys on every load.
 static List<Storey> ActualLayers(Item item)=>item.Building.OrderedStoreys();
 static float RoofHeight(Item item)=>item.Building.RoofHeight();
 static List<Storey> Layers(Item item){var list=ActualLayers(item);if(item.kind==BoardwalkGroupKind)return list;list.Add(new Storey{id=RoofStoreyId,height=RoofHeight(item)});return list;}
 bool ViewingRoof(Placed house)=>house!=null&&IsBuilding(house.data)&&room==house.go&&activeLevel==Layers(house.data).Count-1;
 static string LayerName(Storey layer,int index)=>layer.id==RoofStoreyId?global::Seaside.LocalizedText.Get("d082a2efe25e8eac"):(index+1)+global::Seaside.LocalizedText.Get("396b6c05fce66524");
 static string AssignedLayerName(List<Storey> layers,int id){int index=layers.FindIndex(l=>l.id==id);return index<0?global::Seaside.LocalizedText.Get("52496e5aeff43353"):LayerName(layers[index],index);}
 string CurrentLayerName {get{var house=CurrentHouse();if(house==null)return global::Seaside.LocalizedText.Get("ad9a748bf086392a");var layers=Layers(house.data);int i=Mathf.Clamp(activeLevel,0,layers.Count-1);return LayerName(layers[i],i);}}
}
}
