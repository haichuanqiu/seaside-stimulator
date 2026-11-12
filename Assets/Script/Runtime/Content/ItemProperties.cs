using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
public enum ItemPropertyType { Float, Integer, Boolean, Color, Vector3, Text }

[Serializable] public sealed class ItemPropertyValue {
 public string key;
 public ItemPropertyType type;
 public float number;
 public int integer;
 public bool boolean;
 public Color color=Color.white;
 public Vector3 vector;
 public string text;
}

// Instance values only. Limits and labels belong to the editor or preset definition.
[Serializable] public sealed class ItemProperties {
 public List<ItemPropertyValue> values=new List<ItemPropertyValue>();
 ItemPropertyValue Find(string key,ItemPropertyType type,bool create){
  if(string.IsNullOrWhiteSpace(key))throw new ArgumentException(global::Seaside.LocalizedText.Get("d8e47e60477e313e"),nameof(key));
  if(values==null)values=new List<ItemPropertyValue>();
  var value=values.Find(entry=>entry!=null&&entry.key==key);
  if(value!=null&&value.type!=type)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("51da1490a8d0cfa6")+key);
  if(value==null&&create){value=new ItemPropertyValue{key=key,type=type};values.Add(value);}
  return value;
 }
 public float GetFloat(string key,float fallback=0)=>Find(key,ItemPropertyType.Float,false)?.number??fallback;
 public void SetFloat(string key,float value){if(float.IsNaN(value)||float.IsInfinity(value))throw new ArgumentOutOfRangeException(nameof(value));Find(key,ItemPropertyType.Float,true).number=value;}
 public int GetInteger(string key,int fallback=0)=>Find(key,ItemPropertyType.Integer,false)?.integer??fallback;
 public void SetInteger(string key,int value)=>Find(key,ItemPropertyType.Integer,true).integer=value;
 public bool GetBoolean(string key,bool fallback=false)=>Find(key,ItemPropertyType.Boolean,false)?.boolean??fallback;
 public void SetBoolean(string key,bool value)=>Find(key,ItemPropertyType.Boolean,true).boolean=value;
 public Color GetColor(string key,Color fallback)=>Find(key,ItemPropertyType.Color,false)?.color??fallback;
 public void SetColor(string key,Color value)=>Find(key,ItemPropertyType.Color,true).color=value;
 public Vector3 GetVector3(string key,Vector3 fallback)=>Find(key,ItemPropertyType.Vector3,false)?.vector??fallback;
 public void SetVector3(string key,Vector3 value)=>Find(key,ItemPropertyType.Vector3,true).vector=value;
 public string GetText(string key,string fallback="")=>Find(key,ItemPropertyType.Text,false)?.text??fallback;
 public void SetText(string key,string value)=>Find(key,ItemPropertyType.Text,true).text=value;
}
}
