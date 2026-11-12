using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
 public enum SceneNodeKind { Island, Region, Layer, Item, Primitive }
 [Serializable] public sealed class SceneNode {
  public string id,parent,name,interaction,placedUid,sourceUid,partPath;
  public SceneNodeKind type;
  public int primitive=-1;
  public string houseScope,houseOwner;public int houseStorey;
  public bool poseEdited,hidden,houseExterior;
  public Vector3 position,angles,localScale=Vector3.one;
 }
 [Serializable] public sealed class SceneHierarchy {
  public List<SceneNode> nodes=new List<SceneNode>();
  [NonSerialized] Dictionary<string,SceneNode> index;[NonSerialized] List<SceneNode> indexedNodes;[NonSerialized] int indexedCount=-1;
  public void Invalidate(){index=null;}
  public SceneNode Find(string id){if(string.IsNullOrEmpty(id)||nodes==null)return null;if(index==null||indexedNodes!=nodes||indexedCount!=nodes.Count){index=new Dictionary<string,SceneNode>(StringComparer.Ordinal);foreach(var n in nodes)if(n!=null&&!string.IsNullOrEmpty(n.id)&&!index.ContainsKey(n.id))index.Add(n.id,n);indexedNodes=nodes;indexedCount=nodes.Count;}return index.TryGetValue(id,out var found)?found:null;}
  public List<SceneNode> Children(string id)=>nodes.FindAll(n=>n.parent==id);
  public bool Descendant(string id,string ancestor){var n=Find(id);for(int remaining=nodes.Count;n!=null&&remaining-->=0;n=Find(n.parent))if(n.id==ancestor)return true;return false;}
  public static bool Accepts(SceneNodeKind parent,SceneNodeKind child){
   if(child==SceneNodeKind.Island)return false;
   switch(parent){case SceneNodeKind.Island:return child==SceneNodeKind.Region;case SceneNodeKind.Region:case SceneNodeKind.Layer:return child==SceneNodeKind.Item||child==SceneNodeKind.Layer;case SceneNodeKind.Item:return child==SceneNodeKind.Item||child==SceneNodeKind.Primitive;default:return false;}
  }
  public bool CanMove(string id,string parent){var n=Find(id);var p=Find(parent);return n!=null&&p!=null&&n.type!=SceneNodeKind.Region&&string.IsNullOrEmpty(n.houseScope)&&n.id!=p.id&&!(p.type==SceneNodeKind.Item&&!string.IsNullOrEmpty(n.placedUid))&&!Descendant(p.id,n.id)&&Accepts(p.type,n.type);}
  public void Move(string id,string parent){if(!CanMove(id,parent))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("67101222521226af"));Find(id).parent=parent;}
  public void Validate(){
   Invalidate();
   if(nodes==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("3814a6eb88140e89"));var bound=new HashSet<string>();var ids=new HashSet<string>();int islands=0;foreach(var n in nodes){if(n==null||!Enum.IsDefined(typeof(SceneNodeKind),n.type))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("9d780072a1b2c4fe"));if(!string.IsNullOrEmpty(n.placedUid)&&!bound.Add(n.placedUid))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("dfe1e7fdf6136616"));if(!string.IsNullOrEmpty(n.interaction)&&n.type!=SceneNodeKind.Layer&&n.type!=SceneNodeKind.Item)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("a697388b1dafd02c"));if(n.type==SceneNodeKind.Primitive&&n.primitive>=0&&!Enum.IsDefined(typeof(PrimitiveType),n.primitive))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("ed0b016be0320baa"));if(string.IsNullOrEmpty(n.id)||!ids.Add(n.id))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("b7305134241ab290"));if(n.type==SceneNodeKind.Island){islands++;if(!string.IsNullOrEmpty(n.parent))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("abe49e9d02dfa044"));}}
   if(islands!=1)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("68651297ba0094b4"));
   foreach(var n in nodes){if(n.type==SceneNodeKind.Island)continue;var p=Find(n.parent);if(p==null||!Accepts(p.type,n.type))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("f1fda62649e3bae4")+n.name);var seen=new HashSet<string>();for(var cursor=n;cursor!=null;cursor=Find(cursor.parent))if(!seen.Add(cursor.id))throw new InvalidOperationException(global::Seaside.LocalizedText.Get("c5ce97e648ecfce8"));}
  }
 }
 // Extensions register an interaction key here and set that key in a preset JSON.
 public static class SceneInteractionRegistry {
  static readonly Dictionary<string,Action<ResortEditor,string>> handlers=new Dictionary<string,Action<ResortEditor,string>> {
   {"building",(e,id)=>e.OpenBuildingHierarchy(id)}, {"marina",(e,id)=>e.OpenMarinaHierarchy(id)},
   {"boardwalkGroup",(e,id)=>e.OpenBuildingHierarchy(id)}, {"curve",(e,id)=>e.OpenCurveHierarchy(id)},
   {"vessel",(e,id)=>e.OpenObjectHierarchy(id)}
  };
  public static void Register(string key,Action<ResortEditor,string> handler){if(string.IsNullOrEmpty(key)||handler==null)throw new ArgumentException("Interaction requires a key and handler");handlers[key]=handler;}
  public static bool Open(string key,ResortEditor editor,string id){if(string.IsNullOrEmpty(key)||!handlers.TryGetValue(key,out var handler))return false;handler(editor,id);return true;}
 }
}
