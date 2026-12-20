using System.Collections.Generic;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    // One owner and one template per list. Keep existing rows in sibling order.
    internal sealed class ReusableRows<T> where T : Component
    {
        readonly List<T> rows = new();
        int used, visible;

        public void Begin() => used = 0;

        public T Next(T template, Transform parent)
        {
            if (used == rows.Count) rows.Add(Object.Instantiate(template, parent, false));
            return rows[used++];
        }

        public void Finish()
        {
            for (int i = used; i < visible; i++) rows[i].gameObject.SetActive(false);
            for (int i = visible; i < used; i++) rows[i].gameObject.SetActive(true);
            visible = used;
        }
    }
}
