using UnityEngine;

namespace CoralBayNext.Presentation
{
    // Measure headroom in world metres even when the passage is resized.
    public sealed class PassageTransom : MonoBehaviour
    {
        public Transform passage;
        public PassageLandings landings;
        public MeshRenderer glass;
        const float Clearance=3f;

        void OnEnable()=>Fit();
        void LateUpdate()=>Fit();

        void Fit()
        {
            if(!passage || !landings || !glass)return;
            var frame=transform.parent;
            var bottom=passage.TransformPoint(landings.lower)+Vector3.up*Clearance;
            var top=passage.TransformPoint(landings.upper);
            bool visible=top.y-bottom.y>.0001f;
            if(glass.enabled!=visible)glass.enabled=visible;
            if(!visible)return;
            float lo=frame.InverseTransformPoint(bottom).y, hi=frame.InverseTransformPoint(top).y;
            var pos=transform.localPosition;
            pos.y=(lo+hi)*.5f;
            var size=transform.localScale;
            size.y=hi-lo;
            if(transform.localPosition!=pos)transform.localPosition=pos;
            if(transform.localScale!=size)transform.localScale=size;
        }
    }
}
