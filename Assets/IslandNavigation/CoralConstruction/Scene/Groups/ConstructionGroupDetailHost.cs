using System;
using UnityEngine;
namespace CoralConstruction.Scene {
 public sealed class ConstructionGroupDetailHost : MonoBehaviour {
  [SerializeField] ConstructionGroupDetailView[] views;
  public bool TryShow(ConstructionGroupDisplay display){
   if(display==null || !display.CanEnter || views==null)return false;ConstructionGroupDetailView selected=null;
   foreach(var view in views)if(view && string.Equals(view.ViewId,display.DetailViewId,StringComparison.Ordinal)){if(selected)throw new InvalidOperationException("Duplicate group detail view: "+display.DetailViewId);selected=view;}
   if(!selected)return false;foreach(var view in views)if(view && view!=selected)view.Hide();selected.gameObject.SetActive(true);selected.Show(display);return true;
  }
  public void Hide(){if(views!=null)foreach(var view in views)if(view)view.Hide();}
 }
}
