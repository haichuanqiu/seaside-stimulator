using System;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class SurfaceTagSource : MonoBehaviour, ISurfaceTagSource
    {
        [SerializeField] string[] tags = Array.Empty<string>();

        public bool HasTag(string tag) =>
            Array.Exists(tags, value => string.Equals(value, tag, StringComparison.OrdinalIgnoreCase));
    }
}
