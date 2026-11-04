using System;
using UnityEngine;

namespace Seaside {
[DisallowMultipleComponent]
public sealed class PresetStudioWorkspace : MonoBehaviour {
 public int definitionId=32;
 public static event Action<int,ResortEditor.Layout> PublishRequested;
 public static bool Publish(int id,ResortEditor.Layout layout){if(PublishRequested==null)return false;PublishRequested(id,layout);return true;}
}
}
