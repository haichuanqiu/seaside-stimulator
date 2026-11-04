using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
[Serializable] public class Storey {public int id;public float height;}
[Serializable] public class FloorOverride {public string key;public int storey;public bool removed;}
public class FloorMembership:MonoBehaviour {
 public string owner,item,key;public int storey;public float localHeight;public bool roof,wall,itemMember;
 Renderer target;MaterialPropertyBlock properties;bool tinted;
 public void Visual(bool visible,bool colorize,Color color){
  if(wall||itemMember){foreach(var r in GetComponentsInChildren<Renderer>(true))r.enabled=visible;return;}
  if(!target)target=GetComponent<Renderer>();if(!target)return;target.enabled=visible;
  if(colorize){if(properties==null)properties=new MaterialPropertyBlock();properties.SetColor("_BaseColor",color);properties.SetColor("_Color",color);target.SetPropertyBlock(properties);tinted=true;}
  else if(tinted){target.SetPropertyBlock(null);tinted=false;}
 }
}
}
