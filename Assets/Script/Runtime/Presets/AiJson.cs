using System;
using Newtonsoft.Json.Linq;
namespace Seaside {
// Shared input handling only; each editor keeps its own schema and domain validation.
public static class AiJson {
 public static JObject ReadObject(string text,int maxLength){
  if(string.IsNullOrWhiteSpace(text)||text.Length>maxLength)throw new FormatException(global::Seaside.LocalizedText.Get("51925bc276d6e886")+maxLength+global::Seaside.LocalizedText.Get("3f887b9010530a76"));
  text=text.Trim();
  if(text.StartsWith("```")){
   int line=text.IndexOf('\n');if(line<0||!text.EndsWith("```"))throw new FormatException(global::Seaside.LocalizedText.Get("25ffb31b42e39653"));
   text=text.Substring(line+1,text.Length-line-4).Trim();
  }
  return JObject.Parse(text,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
 }
}
}
