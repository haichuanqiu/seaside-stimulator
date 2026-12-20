using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class NatureDiscoveryPoint : MonoBehaviour
    {
        [Tooltip("Stable within the island. Keep this ID unchanged after players discover it.")]
        public string id;
        public string displayNameKey;
        public string displayName => GameText.Get(displayNameKey);
        public GameObject fishPrefab;
        [Min(1)] public int fishCount=5;
        [Min(.01f)] public float fishScale=1.5f;
        [Min(.1f),Tooltip("Fish-school radius in local metres, also used by map and route queries.")]
        public float radius=1.5f;
        [Min(.1f)] public float discoveryDistance=11;
        public float WorldRadius=>Mathf.Max(0,radius)*Mathf.Max(Mathf.Abs(transform.lossyScale.x),Mathf.Abs(transform.lossyScale.z));
        public bool Contains(Vector3 point){var d=point-transform.position;return d.x*d.x+d.z*d.z<=WorldRadius*WorldRadius;}
        public bool IntersectsSegment(Vector3 start,Vector3 end)
        {
            var center=transform.position;var a=new Vector2(start.x-center.x,start.z-center.z);var b=new Vector2(end.x-center.x,end.z-center.z);var d=b-a;
            float t=d.sqrMagnitude>0?Mathf.Clamp01(-Vector2.Dot(a,d)/d.sqrMagnitude):0;return (a+t*d).sqrMagnitude<=WorldRadius*WorldRadius;
        }
        public Vector3 ClosestPoint(Vector3 point)
        {
            var center=transform.position;var delta=new Vector2(point.x-center.x,point.z-center.z);var offset=Vector2.ClampMagnitude(delta,WorldRadius);
            return new Vector3(center.x+offset.x,center.y,center.z+offset.y);
        }
        void OnDrawGizmos()
        {
            Gizmos.color=new Color(.1f,.9f,.7f,.85f);var center=transform.position;float r=WorldRadius;var previous=center+Vector3.right*r;
            for(int i=1;i<=64;i++){float angle=i*Mathf.PI*2/64;var next=center+new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r);Gizmos.DrawLine(previous,next);previous=next;}
        }
        void OnDrawGizmosSelected()
        {
            Gizmos.color=new Color(1,.8f,.2f,.7f);Gizmos.DrawWireSphere(transform.position,discoveryDistance);
        }
    }
}
