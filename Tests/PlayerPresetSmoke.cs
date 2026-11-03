// Run in Play mode: unity command script eval_file --file Tests/PlayerPresetSmoke.cs
// Uses a temporary library and restores the scene snapshot; does not write the player's library.
var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var editor=UnityEngine.Object.FindFirstObjectByType<Seaside.ResortEditor>();
if(!UnityEngine.Application.isPlaying||editor==null)throw new System.Exception("Enter Play mode first");
var type=editor.GetType();
System.Func<string,object[],object> call=(name,args)=>type.GetMethod(name,flags).Invoke(editor,args);
System.Func<string,object> get=name=>type.GetField(name,flags).GetValue(editor);
System.Action<string,object> set=(name,value)=>type.GetField(name,flags).SetValue(editor,value);
System.Action<bool,string> check=(ok,message)=>{if(!ok)throw new System.Exception(message);};
var fixture=new Seaside.AssemblyPreset{name="Smoke chair"};
fixture.parts.Add(new Seaside.AssemblyPart{id="frame",name="Frame",parent="",primitive="Group",position=new UnityEngine.Vector3(1,0,0),rotation=new UnityEngine.Vector3(0,90,0)});
fixture.parts.Add(new Seaside.AssemblyPart{id="seat",name="Seat",parent="frame",primitive="Cube",position=new UnityEngine.Vector3(0,1,0),scale=new UnityEngine.Vector3(2,.2f,2),color="#32A891"});
fixture.parts.Add(new Seaside.AssemblyPart{id="leg",name="Leg",parent="frame",primitive="Cylinder",position=new UnityEngine.Vector3(0,.5f,0),scale=new UnityEngine.Vector3(.2f,.5f,.2f),color="#E8C078"});
var json=Seaside.AssemblyProtocol.Json(fixture);
var allowed=new System.Collections.Generic.HashSet<string>{"Cube","Cylinder"};
check(Seaside.AssemblyProtocol.Parse(json,allowed).parts.Count==3,"Protocol roundtrip");
check(Seaside.AssemblyProtocol.Parse("```json\n"+json+"\n```",allowed).parts.Count==3,"Fenced JSON");
int rejected=0;
System.Action<string,System.Collections.Generic.ISet<string>> reject=(value,white)=>{try{Seaside.AssemblyProtocol.Parse(value,white);}catch{rejected++;return;}throw new System.Exception("Invalid data accepted");};
reject(json,new System.Collections.Generic.HashSet<string>{"Cube"});
var invalid=Newtonsoft.Json.Linq.JObject.Parse(json);
invalid["parts"][1]["parent"]="seat";reject(invalid.ToString(),allowed);
invalid=Newtonsoft.Json.Linq.JObject.Parse(json);invalid["parts"][1]["id"]="frame";reject(invalid.ToString(),allowed);
invalid=Newtonsoft.Json.Linq.JObject.Parse(json);((Newtonsoft.Json.Linq.JObject)invalid["parts"][1]).Remove("scale");reject(invalid.ToString(),allowed);
invalid=Newtonsoft.Json.Linq.JObject.Parse(json);invalid["parts"][1]["scale"]["x"]=-1;reject(invalid.ToString(),allowed);
invalid=Newtonsoft.Json.Linq.JObject.Parse(json);invalid["parts"][1]["position"]["x"]=101;reject(invalid.ToString(),allowed);
invalid=Newtonsoft.Json.Linq.JObject.Parse(json);invalid["parts"][1]["color"]="banana";reject(invalid.ToString(),allowed);
invalid=Newtonsoft.Json.Linq.JObject.Parse(json);invalid["parts"][1]["parent"]="missing";reject(invalid.ToString(),allowed);
reject("{}",allowed);
var file=System.IO.Path.Combine(UnityEngine.Application.dataPath,"../Temp/player-preset-smoke-"+System.Guid.NewGuid().ToString("N")+".json");
try{
 var store=new Seaside.PlayerPresetStore(file);var saved=store.Save(fixture,false);check(!string.IsNullOrEmpty(saved.id),"Assign stable preset id");
 var reread=new Seaside.PlayerPresetStore(file);check(reread.Error==null&&reread.Presets.Count==1&&reread.Presets[0].parts[1].color=="#32A891","Persistence roundtrip");
 saved.name="Updated chair";store.Save(saved,false);check(new Seaside.PlayerPresetStore(file).Presets.Count==1,"Overwrite same preset");
 var separate=store.Save(saved,true);check(separate.id!=saved.id&&new Seaside.PlayerPresetStore(file).Presets.Count==2,"Save as copy");
 saved.parts[1].position=UnityEngine.Vector3.one*9;check(store.Presets[0].parts[1].position.y==1,"Library copies are independent");
}finally{foreach(var suffix in new[]{"",".bak",".tmp"})if(System.IO.File.Exists(file+suffix))System.IO.File.Delete(file+suffix);}
if((bool)get("presetWorkshop"))call("ClosePresetWorkshop",new object[0]);
string original=(string)call("Snapshot",new object[0]);
string clipboard=UnityEngine.GUIUtility.systemCopyBuffer;
try{
 call("OpenPresetWorkshop",new object[]{fixture});
 var root=(UnityEngine.GameObject)get("presetRoot");
 var seat=root.GetComponentsInChildren<Seaside.AssemblyPartIdentity>().First(p=>p.id=="seat");
 check((seat.transform.localScale-new UnityEngine.Vector3(2,.2f,2)).sqrMagnitude<.001f,"Visual scale");
 check(seat.transform.parent.GetComponent<Seaside.AssemblyPartIdentity>().id=="frame","Visual parenting");
 call("SelectPresetPart",new object[]{"frame"});call("DuplicatePresetPart",new object[0]);
 check(((Seaside.AssemblyPreset)get("presetDraft")).parts.Count==6,"Duplicate group subtree");
 call("DeletePresetPart",new object[0]);check(((Seaside.AssemblyPreset)get("presetDraft")).parts.Count==3,"Delete group subtree");
 call("UndoPreset",new object[0]);check(((Seaside.AssemblyPreset)get("presetDraft")).parts.Count==6,"Workshop undo");
 call("UndoPreset",new object[0]);check(((Seaside.AssemblyPreset)get("presetDraft")).parts.Count==3,"Undo duplication");
 set("presetAiRequest","Modify the current chair with Cube and Cylinder");set("presetAiAllowed",new[]{true,false,false,true,false,false});
 call("OpenPresetAi",new object[0]);call("CopyPresetAiPrompt",new object[0]);
 check(UnityEngine.GUIUtility.systemCopyBuffer.Contains("Smoke chair")&&UnityEngine.GUIUtility.systemCopyBuffer.Contains("Modify the current chair"),"Prompt includes current reference and request");
 set("presetAiResult",json);call("ApplyPresetAi",new object[0]);check(!(bool)get("presetAi"),"AI result applied");
 call("SelectPresetPart",new object[]{"seat"});call("DuplicatePresetPart",new object[0]);check(((Seaside.AssemblyPreset)get("presetDraft")).parts.Count==4,"AI result remains manually editable");
 call("UndoPreset",new object[0]);check(((Seaside.AssemblyPreset)get("presetDraft")).parts.Count==3,"Undo manual edit after AI");
 call("ClosePresetWorkshop",new object[0]);
 var data=new Seaside.ResortEditor.Item{kind=Seaside.ResortContentLibrary.PlayerAssemblyId,assembly=Seaside.AssemblyProtocol.Copy(fixture)};
 call("Add",new object[]{data.kind,new UnityEngine.Vector3(30,1,30),45f,1f,null,null,data});
 string placed=(string)call("Snapshot",new object[0]);check(placed.Contains("Smoke chair"),"Scene embeds assembly");
 call("Restore",new object[]{placed});
 var scene=(System.Collections.IEnumerable)get("objects");bool found=false;foreach(var p in scene){var item=(Seaside.ResortEditor.Item)p.GetType().GetField("data").GetValue(p);if(item.kind!=Seaside.ResortContentLibrary.PlayerAssemblyId)continue;found=true;var go=(UnityEngine.GameObject)p.GetType().GetField("go").GetValue(p);check(item.assembly.parts.Count==3&&go.GetComponentsInChildren<Seaside.AssemblyPartIdentity>().Length==3,"Scene restore reconstructs editable custom asset");}
 check(found,"Custom item survives scene reload");
 // Existing scene copy/move UI must reconstruct the custom preview, rather than an empty root.
 var entries=(System.Collections.IList)get("objects");object custom=null;foreach(var entry in entries){var item=(Seaside.ResortEditor.Item)entry.GetType().GetField("data").GetValue(entry);if(item.kind==Seaside.ResortContentLibrary.PlayerAssemblyId){custom=entry;break;}}
 set("selected",custom);call("BeginCopyOrMove",new object[]{false});
 var preview=(UnityEngine.GameObject)get("preview");check(preview!=null&&preview.GetComponentsInChildren<Seaside.AssemblyPartIdentity>().Length==3,"Scene copy preview");call("Cancel",new object[0]);
 // JsonUtility synthesizes absent reference-type fields: built-in defaults must stay built-in.
 call("Add",new object[]{11,new UnityEngine.Vector3(32,1,30),0f,1f,null,null,null});
 entries=(System.Collections.IList)get("objects");var native=(Seaside.ResortEditor.Item)entries[entries.Count-1].GetType().GetField("data").GetValue(entries[entries.Count-1]);check(native.assembly==null,"Built-in default is not an empty custom preset");
}finally{
 if((bool)get("presetWorkshop"))call("ClosePresetWorkshop",new object[0]);
 call("Restore",new object[]{original});UnityEngine.GUIUtility.systemCopyBuffer=clipboard;
}
return "PASS: protocol roundtrip/fences, 9 invalid cases, save/reload/overwrite/copy, nested transforms, subtree duplicate/delete/undo, AI prompt/reference/import/manual editing, scene persistence";

