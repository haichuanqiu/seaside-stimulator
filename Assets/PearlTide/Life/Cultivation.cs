using System;
using UnityEngine;

namespace PearlTide.Life
{
    [Serializable] public sealed class Cutting
    {
        public string island;
        public int left, right, cell, product;
        public float age, care;
        public bool cleaned;
    }

}
