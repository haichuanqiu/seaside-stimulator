using System;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public interface ITaggedSource
    {
        bool HasTag(string tag);
    }

    public sealed class SurfaceTagSource : MonoBehaviour, ITaggedSource
    {
        [SerializeField] string[] tags = Array.Empty<string>();

        public bool HasTag(string tag) =>
            Array.Exists(tags, value => string.Equals(value, tag, StringComparison.OrdinalIgnoreCase));
    }
}
