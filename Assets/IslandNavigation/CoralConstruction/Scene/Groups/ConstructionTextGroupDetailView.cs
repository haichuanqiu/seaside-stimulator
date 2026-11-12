using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace CoralConstruction.Scene {
 // A configured placeholder; a house/path UI can implement the abstract view instead.
 public sealed class ConstructionTextGroupDetailView : ConstructionGroupDetailView {
  [SerializeField] string viewId="group";
  [SerializeField] Text title;
  [SerializeField] Text content;
  public override string ViewId=>viewId;
  public override void Show(ConstructionGroupDisplay display){if(title)title.text=display.DetailTitle??"";if(content)content.text=string.Join("\n",display.Children.Select(child=>child.Name));}
 }
}
