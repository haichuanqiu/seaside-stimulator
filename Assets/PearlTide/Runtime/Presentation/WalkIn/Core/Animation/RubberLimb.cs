using UnityEngine;

namespace PearlTide.Presentation
{
    // Only the skin follows the curve. The humanoid skeleton still drives props,
    // contact points, procedural swimming and the seated pose.
    [DefaultExecutionOrder(500)]
    public sealed class RubberLimb : MonoBehaviour
    {
        [SerializeField] Transform start, bend, end;
        [SerializeField] Quaternion bindFrame;
        [SerializeField] Transform[] rings;
        [SerializeField] float[] distances;

        public void Bind(Transform a,Transform b,Transform c,Transform[] sections,float[] samples)
        {
            start=a; bend=b; end=c;
            rings=sections;
            distances=samples;
            bindFrame=Quaternion.Inverse(a.rotation)*Quaternion.FromToRotation(Vector3.up,b.position-a.position);
            Evaluate();
        }

        void LateUpdate()=>Evaluate();

        public void Evaluate()
        {
            if(!start || !bend || !end || rings==null)return;
            var a=start.position;
            var b=bend.position;
            var c=end.position;
            var ab=b-a;
            var bc=c-b;
            var frame=start.rotation*bindFrame;
            // Round the corner with a tangent-continuous quadratic. Leave short
            // straight ends so the cuffs meet the hands and shoes at every angle.
            const float lead=.10f;
            var p=a+ab*(lead*2);
            var q=c-bc*(lead*2);
            for(int i=0;i<rings.Length;i++)
            {
                float t=distances[i];
                float u=Mathf.InverseLerp(lead,1-lead,t);
                var center=t<lead ? a+ab*(2*t) : t>1-lead ? c+bc*(2*(t-1)) :
                    Vector3.Lerp(Vector3.Lerp(p,b,u),Vector3.Lerp(b,q,u),u);
                var direction=Vector3.Lerp(ab,bc,u);
                // Parallel transport prevents the tube from twisting as the arm turns.
                if(direction.sqrMagnitude>1e-8f)
                    frame=Quaternion.FromToRotation(frame*Vector3.up,direction)*frame;
                rings[i].SetPositionAndRotation(center,frame);
            }
        }
    }
}
