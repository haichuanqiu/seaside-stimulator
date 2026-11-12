using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seaside {
public static class LocalizedText {
 [Serializable] sealed class Entry { public string key,value; }
 [Serializable] sealed class Table { public Entry[] entries; }
 static Dictionary<string,string> values;
 public static string Get(string key){
  if(values==null){
   var resource=Resources.Load<TextAsset>("Resort/LocalizedText");
   if(!resource)throw new InvalidOperationException("Missing Resort/LocalizedText resource");
   var table=JsonUtility.FromJson<Table>(resource.text);
   if(table?.entries==null)throw new InvalidOperationException("Invalid localized text resource");
   var loaded=new Dictionary<string,string>(StringComparer.Ordinal);
   foreach(var entry in table.entries)loaded.Add(entry.key,entry.value);
   values=loaded;
  }
  if(!values.TryGetValue(key,out var value))throw new KeyNotFoundException("Missing localized text: "+key);
  return value;
 }
}
}
