using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 const int RoofStoreyId=-1;
 // The roof is a derived layer, so older layouts gain it without duplicating
 // rooms, moving furniture, or accumulating empty storeys on every load.
 static List<Storey> ActualLayers(Item item){var list=new List<Storey>(item.storeys);list.RemoveAll(l=>l.id==RoofStoreyId);list.Sort((a,b)=>a.height.CompareTo(b.height));return list;}
 static float RoofHeight(Item item){
  float top=.26f;var levels=ActualLayers(item);
  foreach(var level in levels){float levelTop=level.height;bool hasRoom=false;foreach(var block in item.blocks)if(block.storey==level.id||Mathf.Abs(block.origin.y-level.height)<.03f){levelTop=Mathf.Max(levelTop,block.Max.y);hasRoom=true;}if(!hasRoom)levelTop=level.height+3.3f;top=Mathf.Max(top,levelTop);}
  foreach(var block in item.blocks)top=Mathf.Max(top,block.Max.y);return top+item.roofLayerOffset.y;
 }
 static List<Storey> Layers(Item item){var list=ActualLayers(item);if(item.kind==BoardwalkGroupKind)return list;list.Add(new Storey{id=RoofStoreyId,height=RoofHeight(item)});return list;}
 bool ViewingRoof(Placed house)=>house!=null&&house.data.kind==0&&room==house.go&&activeLevel==Layers(house.data).Count-1;
 static string LayerName(Storey layer,int index)=>layer.id==RoofStoreyId?"屋顶层":(index+1)+" 层";
 static string AssignedLayerName(List<Storey> layers,int id){int index=layers.FindIndex(l=>l.id==id);return index<0?"未分配":LayerName(layers[index],index);}
 string CurrentLayerName {get{var house=CurrentHouse();if(house==null)return "1 层";var layers=Layers(house.data);int i=Mathf.Clamp(activeLevel,0,layers.Count-1);return LayerName(layers[i],i);}}
}
}
