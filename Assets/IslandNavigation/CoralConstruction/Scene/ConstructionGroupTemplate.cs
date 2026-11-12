using System;
using System.Collections.Generic;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Authoring data only. A placed ordinary group never refers back to this template.
 [CreateAssetMenu(menuName="Coral Construction/Group Template",fileName="GroupTemplate")]
 public sealed class ConstructionGroupTemplate : ScriptableObject {
  [Serializable] public sealed class Part {
   public string id;
   public string parentId;
   public string name;
   public ConstructionItem item; // null represents an ordinary nested group
   public Vector3 position;
   public Quaternion rotation=Quaternion.identity;
   public Vector3 scale=Vector3.one;
  }
  [SerializeField,HideInInspector] List<Part> parts=new List<Part>();
  public IReadOnlyList<Part> Parts=>parts.AsReadOnly();
 }
}
