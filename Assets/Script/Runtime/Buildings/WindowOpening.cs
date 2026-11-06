using System;
using UnityEngine;
namespace Seaside {
[Serializable] public class WindowOpening {
 public bool anchored,panoramic,door,glassDoor,slidingDoor,defaultEntranceDoor;public Vector3 anchor;public int wall;public float x,y,width=2,height=1.4f;
 public Rect Bounds=>new Rect(x-width/2,y-height/2,width,height);
}
}
