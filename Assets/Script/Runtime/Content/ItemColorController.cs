using System;
using UnityEngine;
namespace Seaside {
public sealed class ItemColorController : ItemController {
 public override int EditorOrder=>10;
 public override void DrawEditor(ItemEditorContext editor){var current=Color;var next=current;for(int i=0;i<3;i++)next[i]=editor.Slider(global::Seaside.LocalizedText.Get("4b8b25735e9b4d37")+"RGB"[i],current[i],0,1);if(next!=current)editor.Change(()=>SetColor(next));}
 [Serializable] sealed class State {public Color color=Color.white;public bool overridden;}
 [SerializeField] Renderer[] targets;
 [SerializeField] Color color=Color.white;
 bool overridden;
 MaterialPropertyBlock block;
 Renderer[] Targets(){if(targets==null||targets.Length==0)targets=GetComponentsInChildren<Renderer>(true);return targets;}
 public Color Color {get{if(!overridden)foreach(var target in Targets())if(target&&target.sharedMaterial){var material=target.sharedMaterial;if(material.HasProperty("_BaseColor"))return material.GetColor("_BaseColor");if(material.HasProperty("_Color"))return material.GetColor("_Color");}return color;}}
 public void SetColor(Color value){color=value;overridden=true;if(block==null)block=new MaterialPropertyBlock();foreach(var target in Targets())if(target){target.GetPropertyBlock(block);block.SetColor("_BaseColor",value);block.SetColor("_Color",value);target.SetPropertyBlock(block);}}
 public override string CaptureData()=>JsonUtility.ToJson(new State{color=color,overridden=overridden});
 public override void RestoreData(string json){var state=JsonUtility.FromJson<State>(json);if(state==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("db24346704139a7e"));overridden=false;if(state.overridden)SetColor(state.color);}
}
}
