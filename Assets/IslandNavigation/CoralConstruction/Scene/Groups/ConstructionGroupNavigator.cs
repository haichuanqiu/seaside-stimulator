using System;
using CoralConstruction.Core;

namespace CoralConstruction.Scene {
 // The tree UI can query presentation and ask to enter a group without knowing its kind.
 public sealed class ConstructionGroupNavigator : IDisposable {
  readonly ConstructionDocument document;
  readonly ConstructionGroupBehaviorRegistry behaviors;
  readonly ConstructionGroupDetailHost details;
  public string CurrentGroupId { get; private set; }
  public event Action Changed;
  public ConstructionGroupNavigator(ConstructionDocument document,ConstructionGroupBehaviorRegistry behaviors,ConstructionGroupDetailHost details){this.document=document??throw new ArgumentNullException(nameof(document));this.behaviors=behaviors??throw new ArgumentNullException(nameof(behaviors));this.details=details?details:throw new ArgumentNullException(nameof(details));document.Changed+=OnDocumentChanged;}
  public bool TryDescribe(string id,out ConstructionGroupDisplay display){display=null;if(!document.TryGet(id,out var node) || !behaviors.TryGet(node,out _))return false;display=behaviors.Describe(document,node);return true;}
  public bool Enter(string id){if(!TryDescribe(id,out var display) || !display.CanEnter || !details.TryShow(display))return false;CurrentGroupId=id;Changed?.Invoke();return true;}
  public void Exit(){if(CurrentGroupId==null)return;CurrentGroupId=null;details.Hide();Changed?.Invoke();}
  void OnDocumentChanged(){if(CurrentGroupId!=null && (!TryDescribe(CurrentGroupId,out var display) || !display.CanEnter || !details.TryShow(display))){CurrentGroupId=null;details.Hide();}Changed?.Invoke();}
  public void Dispose(){document.Changed-=OnDocumentChanged;details.Hide();CurrentGroupId=null;}
 }
}
