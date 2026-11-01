using System;
namespace Seaside {
[Serializable] public class BezierAnchorBinding {
 public bool active;public string target,type,keyId,label;public int index,side;public float t,heightOffset;
 public bool edgeSlotSet;public int edgeSlot;
 public string Identity=>edgeSlotSet?target+":edgeSlot:"+edgeSlot+":"+side:target+":"+type+":"+keyId+":"+index+":"+side+":"+t.ToString("R");
 public BezierAnchorBinding Copy()=>new BezierAnchorBinding{target=target,type=type,keyId=keyId,label=label,index=index,side=side,t=t,edgeSlotSet=edgeSlotSet,edgeSlot=edgeSlot};
}
}
