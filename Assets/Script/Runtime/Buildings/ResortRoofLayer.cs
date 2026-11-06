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
 static string LayerName(Storey layer,int index)=>layer.id==RoofStoreyId?"屋顶层":(index+1)+" 层";
 static string AssignedLayerName(List<Storey> layers,int id){int index=layers.FindIndex(l=>l.id==id);return index<0?"未分配":LayerName(layers[index],index);}
 string CurrentLayerName {get{var house=CurrentHouse();if(house==null)return "1 层";var layers=Layers(house.data);int i=Mathf.Clamp(activeLevel,0,layers.Count-1);return LayerName(layers[i],i);}}
}
}
