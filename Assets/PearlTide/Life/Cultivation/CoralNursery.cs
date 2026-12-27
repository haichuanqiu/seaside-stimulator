using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Life
{
    internal static class CoralNursery
    {
        internal const int Incubation = 75;
        static readonly string[] Native = { "postmark", "blue-bay", "crescent", "firefly-cove" };

        internal static int Pair(int a, int b)
        {
            if (a < 0 || a >= Native.Length || b < 0 || b >= Native.Length || a == b) return -1;
            if (a > b) (a,b) = (b,a);
            return (a == 0 ? 3 : a == 1 ? 5 : 6) + b;
        }

        internal static Cutting Create(string island, int a, int b, int cell, Func<string,bool> grown)
        {
            int product = Pair(a,b);
            if (product < 0 || cell < 0 || cell >= 8 || !grown(Native[a]) || !grown(Native[b])) return null;
            return new Cutting { left=a, right=b, product=product, island=island, cell=cell };
        }

        internal static bool Advance(List<Cutting> rack, float dt)
        {
            bool matured = false;
            foreach (var c in rack)
            {
                if (c.age >= Incubation) continue;
                c.age = Math.Min(Incubation,c.age+dt);
                matured |= c.age >= Incubation;
            }
            return matured;
        }

        internal static bool Care(Cutting cutting, string island, float dt)
        {
            if (cutting == null || cutting.island != island || cutting.cleaned ||
                cutting.age >= Incubation || dt <= 0) return false;
            cutting.care += Mathf.Min(.1f,dt);
            return cutting.care >= 1.25f;
        }

        internal static void Clean(Cutting cutting)
        {
            cutting.cleaned = true;
            cutting.age = Mathf.Min(Incubation,cutting.age+40);
        }
    }
}
