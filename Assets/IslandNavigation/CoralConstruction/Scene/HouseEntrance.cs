using CoralConstruction.Core;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Put this on a house prefab root; leave Entrance empty for houses without a connection.
 public sealed class HouseEntrance : MonoBehaviour {
  [SerializeField] Transform entrance;
  public Transform Anchor => entrance && entrance.IsChildOf(transform) ? entrance : null;
  public bool TryGetLocalPose(out HouseEntrancePose pose){
   pose=default;if(!entrance || !entrance.IsChildOf(transform))return false;
   pose=new HouseEntrancePose(transform.InverseTransformPoint(entrance.position),Quaternion.Inverse(transform.rotation)*entrance.rotation);return true;
  }
 }
}
