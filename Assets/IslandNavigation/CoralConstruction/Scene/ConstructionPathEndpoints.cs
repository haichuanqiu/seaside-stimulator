using System;
using UnityEngine;

namespace CoralConstruction.Scene {
 // Add to a path's visual root; path rendering subscribes to EndpointMoved.
 public sealed class ConstructionPathEndpoints : MonoBehaviour {
  [SerializeField] Transform start,end,startInterior,endInterior;
  public event Action<bool,Vector3> EndpointMoved;
  public bool TryGet(bool first,out Vector3 position,out Vector3 outward){var a=first?start:end;var b=first?(startInterior?startInterior:end):(endInterior?endInterior:start);position=default;outward=default;if(!a || !b)return false;position=a.position;outward=a.position-b.position;outward.y=0;return outward.sqrMagnitude>.000001f;}
  public void Move(bool first,Vector3 position){var target=first?start:end;if(!target || (target.position-position).sqrMagnitude<.0000001f)return;target.position=position;EndpointMoved?.Invoke(first,position);}
 }
}
