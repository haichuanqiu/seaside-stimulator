System.Action<bool,string> check=(ok,label)=>{if(!ok)throw new System.Exception(label);};
check((int)Seaside.AiJson.ReadObject("```json\n{\"version\":1}\n```",100)["version"]==1,"JSON fence");
int rejected=0;foreach(var value in new[]{"", "```json\n{}", "{\"x\":1,\"x\":2}", "[]", new string('x',101)}){try{Seaside.AiJson.ReadObject(value,100);}catch{rejected++;}}
check(rejected==5,"Shared input rejection");
var keys=new System.Collections.Generic.List<Seaside.BezierKey>{new Seaside.BezierKey(UnityEngine.Vector3.zero,UnityEngine.Vector3.forward),new Seaside.BezierKey(UnityEngine.Vector3.forward*10,UnityEngine.Vector3.forward)};
var json=Seaside.SlideAiProtocol.Export("slide",keys).ToString();check(Seaside.SlideAiProtocol.Parse("```json\n"+json+"\n```","slide").Count==2,"Slide roundtrip through shared input");
bool duplicateRejected=false;try{Seaside.SlideAiProtocol.Parse(json.Replace("\"version\": 1","\"version\": 1, \"version\": 2"),"slide");}catch{duplicateRejected=true;}check(duplicateRejected,"Slide duplicate properties rejected");
return "PASS: fenced JSON, 5 invalid inputs, slide roundtrip and duplicate field rejection";

