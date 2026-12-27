using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // A path keeps local deck samples and the connections needed by scene queries.
    [DisallowMultipleComponent]
    public sealed class WalkwaySurface : MonoBehaviour
    {
        [System.Serializable] public struct Link
        {
            public string destination;
            public bool edge;
            public float gap;
        }
        public string identity;
        public float width;
        public float topHeight=.27f; // Also used by scenes baked before paths carried their height.
        public List<Vector3> knots=new();
        public List<Link> links=new();
    }
}
