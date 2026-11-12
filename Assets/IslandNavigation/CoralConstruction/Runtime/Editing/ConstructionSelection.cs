using System;

namespace CoralConstruction.Core {
 // Selection is transient editor state, never serialized into the layout.
 public sealed class ConstructionSelection : IDisposable {
  readonly ConstructionDocument document;
  public string SelectedId { get; private set; }
  public event Action<string> Changed;
  public ConstructionSelection(ConstructionDocument document){this.document=document ?? throw new ArgumentNullException(nameof(document));document.Changed+=OnDocumentChanged;}
  public void Select(string id){if(id!=null && !document.TryGet(id,out _))throw new InvalidOperationException("Cannot select an unknown item.");if(SelectedId==id)return;SelectedId=id;Changed?.Invoke(id);}
  void OnDocumentChanged(){if(SelectedId!=null && !document.TryGet(SelectedId,out _))Select(null);}
  public void Dispose(){document.Changed-=OnDocumentChanged;}
 }
}
