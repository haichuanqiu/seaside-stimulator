using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    [RequireComponent(typeof(Light))]
    internal sealed class RoomLamp : MonoBehaviour
    {
        internal static readonly HashSet<Light> Sources=new();
        Light source;
        void OnEnable(){source=GetComponent<Light>();Sources.Add(source);}
        void OnDisable()=>Sources.Remove(source);
    }
}
