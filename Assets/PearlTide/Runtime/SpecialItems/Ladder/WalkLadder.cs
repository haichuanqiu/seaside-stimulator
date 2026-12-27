using PearlTide.Model.Buildings;
using System.Collections.Generic;
using UnityEngine;

namespace PearlTide.Presentation
{
    public sealed class WalkLadder : MonoBehaviour, IBuildingItemViewPart
    {
        public Transform leftRail, rightRail, rungTemplate;
        public Transform handgrips;
        readonly List<Transform> rungs=new();
        static readonly HashSet<WalkLadder> active=new();
        [SerializeField] Vector3 start,landing;
        Vector3 lastScale;
        [SerializeField] bool posed;
        public Vector3 StartPoint=>transform.TransformPoint(start);
        public Vector3 Landing=>transform.TransformPoint(landing);
        public Vector3 Lip=>transform.TransformPoint(Top(start,landing));
        static Vector3 Top(Vector3 a,Vector3 b)
        {
            var flat=Vector3.ProjectOnPlane(b-a,Vector3.up);
            var reach=Mathf.Min(flat.magnitude,.48f);
            return b-flat.normalized*reach;
        }
        void OnEnable()=>active.Add(this);
        void OnDisable()=>active.Remove(this);
        void LateUpdate()
        {
            if(posed && transform.lossyScale!=lastScale)Apply(start,landing);
        }
        public void ApplyItem(PearlTide.Model.Buildings.ItemNode item)
        {
            if(item.Has<LadderPart>())Apply(item.RequirePart<LadderPart>().start,item.RequirePart<LadderPart>().landing);
        }
        public void Apply(Vector3 a,Vector3 b)
        {
            start=a;landing=b;
            lastScale=transform.lossyScale;
            posed=true;
            var top=Top(a,b);
            var axis=top-a;
            var forward=Vector3.ProjectOnPlane(b-a,Vector3.up).normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            var right=Vector3.Cross(Vector3.up,forward);
            void Beam(Transform part,Vector3 from,Vector3 to,float width)
            {
                part.localPosition=(from+to)*.5f;
                part.localRotation=Quaternion.FromToRotation(Vector3.up,(to-from).normalized);
                var axes=transform.localToWorldMatrix*Matrix4x4.Rotate(part.localRotation);
                part.localScale=new Vector3(width/Mathf.Max(.001f,axes.MultiplyVector(Vector3.right).magnitude),
                    (to-from).magnitude,width/Mathf.Max(.001f,axes.MultiplyVector(Vector3.forward).magnitude));
            }
            if(handgrips)
            {
                handgrips.localPosition=top;
                handgrips.localRotation=Quaternion.LookRotation(forward,Vector3.up);
                handgrips.localScale=new Vector3(1f,1f,Mathf.Max(.12f,Vector3.Distance(top,b))/.48f);
            }
            Beam(leftRail,a-right*.37f,top-right*.37f,handgrips ? .055f : .09f);
            Beam(rightRail,a+right*.37f,top+right*.37f,handgrips ? .055f : .09f);
            int n=Mathf.Clamp(Mathf.CeilToInt(axis.magnitude/.29f),1,256);
            if(rungs.Count==0)
                foreach(Transform t in transform)if(t.name=="Rung")rungs.Add(t);
            while(rungs.Count<n){var t=Instantiate(rungTemplate,transform);t.name="Rung";rungs.Add(t);}
            for(int i=0;i<rungs.Count;i++)
            {
                rungs[i].gameObject.SetActive(i<n);if(i>=n)continue;
                var p=a+axis*((i+.5f)/n);
                Beam(rungs[i],p-right*.37f,p+right*.37f,handgrips ? .065f : .075f);
            }
        }
        // The resort swimmer supplies the centre of the floating body, not its animated feet.
        public static WalkLadder Approach(Vector3 center,Vector3 movement)
        {
            movement.y=0;
            if(movement.sqrMagnitude<.0225f)return null;
            movement.Normalize();
            WalkLadder best=null;
            float nearest=1.05f;
            foreach(var ladder in active)
            {
                if(!ladder || !ladder.posed || !ladder.isActiveAndEnabled)continue;
                var a=ladder.StartPoint;
                var b=ladder.Lip;
                if(center.y<a.y-1.05f || center.y>b.y+.12f)continue;
                var toward=Vector3.ProjectOnPlane(ladder.Landing-a,Vector3.up).normalized;
                var p=Vector3.Lerp(a,b,Mathf.InverseLerp(a.y,b.y,center.y));
                var delta=Vector3.ProjectOnPlane(p-center,Vector3.up);
                float d=delta.magnitude;
                if(d>=nearest || Vector3.Dot(delta,toward)<-.18f)continue;
                if(Vector3.Dot(movement,d>.15f?delta/d:toward)<.5f)continue;
                if(Physics.Raycast(center,delta,out var hit,d,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(ladder.transform))continue;
                best=ladder;nearest=d;
            }
            return best;
        }

        internal static WalkLadder ReachFromDeck(Vector3 feet,Vector3 input)
        {
            WalkLadder best=null;
            float nearest=.85f;
            foreach(var ladder in active)
            {
                if(!ladder.handgrips)continue;
                var delta=feet-ladder.Landing;
                var towardsWater=Vector3.ProjectOnPlane(ladder.StartPoint-ladder.Landing,Vector3.up).normalized;
                if(delta.y<-.18f || delta.y>.35f || Vector3.Dot(input,towardsWater)<.25f)continue;
                float distance=Vector3.ProjectOnPlane(delta,Vector3.up).magnitude;
                if(distance<nearest){nearest=distance;best=ladder;}
            }
            return best;
        }
        internal static WalkLadder Reach(Vector3 feet,bool inWater)
        {
            WalkLadder best=null;float nearest=1.05f;
            foreach(var ladder in active)
            {
                var a=ladder.StartPoint;var b=ladder.Lip;
                if(feet.y<a.y-(inWater?1.8f:.55f) || feet.y>b.y-.1f)continue;
                var p=Vector3.Lerp(a,b,Mathf.InverseLerp(a.y,b.y,feet.y));
                float d=Vector3.ProjectOnPlane(p-feet,Vector3.up).magnitude;
                if(d<nearest){nearest=d;best=ladder;}
            }
            return best;
        }
    }
}
