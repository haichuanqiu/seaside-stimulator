using System;
using System.Collections.Generic;
using UnityEngine;
namespace Seaside {
public interface IEditableItemCurve {
 IReadOnlyList<BezierKey> Points {get;}
 float Width {get;set;}
 void Rebuild();
}
public sealed class ItemCurveController : ItemController, IEditableItemCurve {
 [Serializable] sealed class State {
  public List<BezierKey> keys=new List<BezierKey>();public float width=3,length;
  public bool anchorsFromEnd,demoEntranceConnected,entranceInitialized;
  public float anchorPhase=.5f,branchT;public string branchParent,branchEndEntrance;public int branchSegment,branchSide;
 }
 ResortEditor.Item item;
 public IReadOnlyList<BezierKey> Points=>item?.bezierKeys;
 public float Width {get=>item.pathWidth;set{if(item==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("030e571dbd487ee5"));item.pathWidth=value;Rebuild();}}
 public void Bind(ResortEditor.Item value){item=value;}
 public override void BindItem(ResortEditor.Item value)=>Bind(value);
 static void Apply(ResortEditor.Item target,State s){target.bezierKeys=s.keys??new List<BezierKey>();target.pathWidth=s.width;target.boardwalkLength=s.length;target.anchorsFromEnd=s.anchorsFromEnd;target.demoEntranceConnected=s.demoEntranceConnected;target.entranceInitialized=s.entranceInitialized;target.anchorPhase=s.anchorPhase;target.branchT=s.branchT;target.branchParent=s.branchParent;target.branchEndEntrance=s.branchEndEntrance;target.branchSegment=s.branchSegment;target.branchSide=s.branchSide;}
 public static void RestoreBeforeCreate(ResortEditor.Item item){var json=ItemControllers.DataFor(item.controllerData,typeof(ItemCurveController).FullName);if(json!=null){var state=JsonUtility.FromJson<State>(json);if(state==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("054ab794ddc8810e"));Apply(item,state);}}
 public override string CaptureData(){if(item==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("030e571dbd487ee5"));return JsonUtility.ToJson(new State{keys=item.bezierKeys,width=item.pathWidth,length=item.boardwalkLength,anchorsFromEnd=item.anchorsFromEnd,demoEntranceConnected=item.demoEntranceConnected,entranceInitialized=item.entranceInitialized,anchorPhase=item.anchorPhase,branchT=item.branchT,branchParent=item.branchParent,branchEndEntrance=item.branchEndEntrance,branchSegment=item.branchSegment,branchSide=item.branchSide});}
 public override void RestoreData(string json){if(item==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("030e571dbd487ee5"));var state=JsonUtility.FromJson<State>(json);if(state==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("054ab794ddc8810e"));Apply(item,state);}
 public void Rebuild(){if(item==null)throw new InvalidOperationException(global::Seaside.LocalizedText.Get("030e571dbd487ee5"));if(item.generator==BezierStairs.Generator){GetComponent<BezierStairs>().Rebuild(item.bezierKeys,item.pathWidth);}else if(item.kind==2){var slide=GetComponent<BezierWaterSlide>()??gameObject.AddComponent<BezierWaterSlide>();slide.Rebuild(item.bezierKeys,item.pathWidth);}else{var boardwalk=GetComponent<BezierBoardwalk>()??gameObject.AddComponent<BezierBoardwalk>();boardwalk.Rebuild(item.bezierKeys,item.pathWidth);}}
}
}
