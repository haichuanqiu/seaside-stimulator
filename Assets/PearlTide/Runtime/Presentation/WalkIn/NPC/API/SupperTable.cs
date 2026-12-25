using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    // A physical use point. The guest never looks up a building ID, parent or save.
    public sealed class SupperTable : MonoBehaviour
    {
        static readonly List<SupperTable> live=new();
        void OnEnable()=>live.Add(this);
        void OnDisable()=>live.Remove(this);
        internal static SupperTable Serving(DiningChair seat)
        {
            foreach(var table in live)
            {
                if(!table||!table.isActiveAndEnabled)continue;
                Vector3 p=seat.transform.InverseTransformPoint(table.transform.position);
                if(p.z<.5f || p.z>1.8f || Mathf.Abs(p.x)>.85f||Mathf.Abs(p.y)>.55f)continue;
                foreach(var other in ResidentItem.Items)
                {
                    if(other is not DiningChair chair || chair==seat)continue;
                    Vector3 local=chair.transform.InverseTransformPoint(table.transform.position);
                    if(local.z>.5f&&local.z<1.8f&&Mathf.Abs(local.x)<.85f&&Mathf.Abs(local.y)<.55f
                        &&Vector3.Dot(seat.transform.forward,chair.transform.forward)<-.5f)return table;
                }
            }
            return null;
        }
    }
}
