using System;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class ReefSwimSite : MonoBehaviour
    {
        [Serializable] public struct Member { public Vector3 offset; public float scale; }
        public GameObject model;
        public Member[] members;
        public Vector3[] waypoints;
        public int seed;
        public float cruiseSpeed, paceVariation, turnDegrees, schoolRadius, schoolHalfHeight;
        public bool followsSeabed, headDown;
        Transform[] bodies;
        Vector3[] floorSamples;
        ReefWildlifeStream water;
        float perimeter;
        float[] segments;
        Bounds bounds;
        float nextSupport;
        Vector3 floorPoint, floorNormal = Vector3.up;
        public int LoadedCount => bodies?.Length ?? 0;

        public void Load(ReefWildlifeStream environment)
        {
            if (LoadedCount > 0 || !model || members == null || members.Length == 0) return;
            water = environment;
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            bounds = mesh.bounds;
            if (followsSeabed) floorSamples = mesh.vertices;
            int count = waypoints?.Length ?? 0;
            segments = new float[count];
            perimeter = 0;
            for (int i=0;i<count;i++)
            {
                segments[i] = Vector3.Distance(waypoints[i], waypoints[(i+1)%count]);
                perimeter += segments[i];
            }
            // The swim shader deforms vertices in each fish's own model space.
            bodies = new Transform[members.Length];
            var block = new MaterialPropertyBlock();
            for (int i=0;i<bodies.Length;i++)
            {
                var child = Instantiate(model, transform);
                bodies[i] = child.transform;
                child.transform.localScale = Vector3.one * members[i].scale;
                block.SetFloat("_SwimPhase", seed*.37f + i*1.33f);
                child.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            }
            Pose(Time.time);
        }

        public void Unload()
        {
            if (bodies != null) foreach (var body in bodies) if (body) Destroy(body.gameObject);
            bodies=null; floorSamples=null; nextSupport=0;
        }

        Vector3 Route(float distance)
        {
            distance=Mathf.Repeat(distance,perimeter);
            for (int i=0;i<segments.Length;i++)
            {
                float length=segments[i];
                if (distance>length) { distance-=length; continue; }
                float t=distance/Mathf.Max(.001f,length);
                return Vector3.Lerp(waypoints[i],waypoints[(i+1)%segments.Length],t);
            }
            return waypoints[0];
        }

        Vector3 Center(float time)
        {
            float phase=seed*.257f;
            if (perimeter>.01f)
            {
                float distance=time*cruiseSpeed+.5f*Mathf.Repeat(phase,perimeter)+paceVariation*Mathf.Sin(time*.32f+phase);
                // Round the joins inside the authored route. Slow-turning sharks begin a bend earlier.
                float bend=Mathf.Min(perimeter*.04f,cruiseSpeed/Mathf.Max(.2f,turnDegrees*Mathf.Deg2Rad));
                return (Route(distance-bend)+2*Route(distance)+Route(distance+bend))*.25f;
            }
            float radius=Mathf.Max(.025f,schoolRadius*.66f);
            float a=time*cruiseSpeed/radius+phase;
            return new Vector3(radius*Mathf.Sin(a),schoolHalfHeight*.6f*Mathf.Sin(a*1.7f),
                radius*.57f*Mathf.Sin(2*a));
        }

        Vector3 MemberPosition(int index,float time)
        {
            var offset=members[index].offset;

            float phase=index*2.399963f+seed*.13f;
            float speed=Mathf.Max(.12f,cruiseSpeed);
            // Longitudinal spacing becomes distance along the route, so followers enter bends later.
            float t=time+offset.z/speed+.26f*Mathf.Sin(time*.61f+phase);
            var center=Center(t);
            var forward=Center(t+.16f)-center;
            var right=Vector3.Cross(Vector3.up,forward).normalized;
            float sway=Mathf.Min(.35f,schoolRadius*.09f)*Mathf.Sin(time*(.74f+.13f*Mathf.Sin(phase))+phase);
            float bob=Mathf.Min(.12f,schoolHalfHeight*.18f)*Mathf.Sin(time*.91f+phase);
            return center+right*(offset.x+sway)+Vector3.up*(offset.y+bob);
        }

        public void Pose(float time)
        {
            if (LoadedCount==0) return;

            for (int i=0;i<members.Length;i++)
            {
                var member=members[i];
                bool individual=members.Length>1 && !followsSeabed;
                var local=individual ? MemberPosition(i,time) : Center(time);
                var heading=individual ? MemberPosition(i,time+.12f)-local : Center(time+.18f)-Center(time-.18f);
                var yaw=heading.sqrMagnitude>1e-8f ? Quaternion.LookRotation(heading) : Quaternion.identity;
                var rotation=transform.rotation*yaw;
                Vector3 p=transform.TransformPoint(individual ? local : local+yaw*member.offset);
                float scale=member.scale*Mathf.Abs(transform.lossyScale.y);
                if (followsSeabed)
                {
                    if (water.Floor(p,out var hit))
                    {
                        var forward=Vector3.ProjectOnPlane(rotation*Vector3.forward,hit.normal);
                        if(forward.sqrMagnitude>.000001f) rotation=Quaternion.LookRotation(forward,hit.normal);
                        p.y=hit.point.y;
                        // Correct the contact plane for relief beneath the spread arms.
                        if(time>=nextSupport || time<nextSupport-.22f)
                        {
                            float required=float.NegativeInfinity;
                            for(int j=0;j<floorSamples.Length;j+=21)
                            {
                                Vector3 offset=rotation*(floorSamples[j]*scale);
                                if(water.Floor(p+offset,out var support)) required=Mathf.Max(required,support.point.y-offset.y);
                            }
                            floorPoint=hit.point; floorNormal=hit.normal;
                            if(!float.IsInfinity(required)) floorPoint.y=required;
                            nextSupport=time+.20f;
                        }
                        p.y=floorPoint.y-(floorNormal.x*(p.x-floorPoint.x)+floorNormal.z*(p.z-floorPoint.z))/Mathf.Max(.2f,floorNormal.y)+.027f;
                    }
                }
                else
                {
                    if(headDown) rotation*=Quaternion.Euler(22+7*Mathf.Sin(time*3+seed),0,0);
                    float top=float.NegativeInfinity, bottom=float.PositiveInfinity;
                    for(int k=0;k<8;k++)
                    {
                        Vector3 corner=new Vector3((k&1)==0?bounds.min.x:bounds.max.x,(k&2)==0?bounds.min.y:bounds.max.y,(k&4)==0?bounds.min.z:bounds.max.z);
                        float y=(rotation*(scale*corner)).y;top=Mathf.Max(top,y);bottom=Mathf.Min(bottom,y);
                    }
                    float ceiling=water.Surface(p)-top-.05f;
                    p.y=Mathf.Min(p.y,ceiling);
                    if(water.Floor(p,out var hit)) p.y=Mathf.Max(p.y,hit.point.y-bottom+.05f);
                }
                bodies[i].SetPositionAndRotation(p,rotation);
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color=new Color(.25f,.85f,.85f,.85f);
            Gizmos.matrix=transform.localToWorldMatrix;
            if(waypoints!=null && waypoints.Length>1)
                for(int i=0;i<waypoints.Length;i++) Gizmos.DrawLine(waypoints[i],waypoints[(i+1)%waypoints.Length]);
            else Gizmos.DrawWireSphere(Vector3.zero,schoolRadius);
        }
#endif
    }
}