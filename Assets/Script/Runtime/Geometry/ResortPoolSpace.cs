using UnityEngine;
namespace Seaside {
public partial class ResortEditor {
 void BindPoolSpace(Placed item){
  if(!item.go||(item.data.kind!=1&&item.data.kind!=22))return;
  var source=item.go.transform.Find("Pool negative space");
  if(!source){var template=ResortContentLibrary.Current.Visual(item.data.kind).transform.Find("Pool negative space");if(!template)return;source=Instantiate(template.gameObject,item.go.transform,false).transform;source.name="Pool negative space";}
  source.GetComponent<NegativeSpaceSource>().excludedRoot=item.go.transform;
 }
}
}
