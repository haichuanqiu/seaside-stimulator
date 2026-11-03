using UnityEngine;
namespace Seaside {
public class BuildingSurface:MonoBehaviour {
 public bool polygon;
 public Mesh ownedMesh;
 void OnDestroy(){if(ownedMesh)Destroy(ownedMesh);}
 public int axis,sign;public float bottom,top;public Vector3 normal;public ResortWall wall;
}
}
