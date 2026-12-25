using UnityEngine;

namespace PearlResort
{
    // Capture the visible pose before moving the controller. Blend after the
    // Animator and procedural poses, without moving collision or interaction points.
    internal sealed class BodyTransition
    {
        readonly Transform hips;
        readonly Transform[] joints;
        readonly Quaternion[] rotations;
        Vector3 position;
        Quaternion facing;
        float started,duration,lift;
        int captured=-1;

        public BodyTransition(Animator rig)
        {
            if(!rig || !rig.isHuman)return;
            hips=rig.GetBoneTransform(HumanBodyBones.Hips);
            // Humanoid body indices through the toes, excluding fingers and eyes.
            joints=new Transform[(int)HumanBodyBones.RightToes+1];
            rotations=new Quaternion[joints.Length];
            for(int i=1;i<joints.Length;i++)joints[i]=rig.GetBoneTransform((HumanBodyBones)i);
            joints[0]=rig.GetBoneTransform(HumanBodyBones.UpperChest);
        }

        public void Begin(float seconds,float arc=0)
        {
            if(!hips)return;
            // Leaving a slide and entering water can happen in the same tick.
            if(captured!=Time.frameCount)
            {
                captured=Time.frameCount;
                hips.GetPositionAndRotation(out position,out facing);
                for(int i=0;i<joints.Length;i++)
                    if(joints[i])rotations[i]=joints[i].localRotation;
            }
            started=Time.time;
            duration=seconds;
            lift=arc;
        }

        public void Clear()=>duration=0;

        public void Apply()
        {
            if(duration<=0 || !hips)return;
            float t=(Time.time-started)/duration;
            if(t>=1){Clear();return;}
            float weight=Mathf.SmoothStep(0,1,t);
            var at=Vector3.Lerp(position,hips.position,weight);
            at.y+=lift*4*weight*(1-weight);
            hips.SetPositionAndRotation(at,Quaternion.Slerp(facing,hips.rotation,weight));
            for(int i=0;i<joints.Length;i++)
                if(joints[i])joints[i].localRotation=Quaternion.Slerp(rotations[i],joints[i].localRotation,weight);
        }
    }
}
