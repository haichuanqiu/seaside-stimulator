using System;
using UnityEngine;

namespace Seaside {
// The scene UI calls this interface; editing state remains owned by ResortEditor.
public partial class ResortEditor {
 public string StatusText=>message;
 public bool GridSnap {get=>snap;set=>snap=value;}
 public float PlacementHeight {get=>height;set=>height=value;}
 public float PlacementScale {get=>scale;set=>scale=value;}
 public void SelectCatalogItem(int id)=>Choose(id);
 public void CancelPlacement()=>Cancel();
 public void UndoEdit()=>UndoHierarchy();
 public void SaveSceneLayout()=>SaveLayout(LocalizedText.Get("8e2d31e4c33af76a")+savePath);
 public void LoadSceneLayout()=>LoadSavedLayout();
 public void OpenPlayerPresets(){Cancel();presetLibrary=true;}
 public void EnterWalkMode()=>EnterWalk();
}
}
