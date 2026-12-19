using UnityEngine;
using Bone=UnityEngine.HumanBodyBones;

namespace Postmark.Surf
{
    // Solve both legs to fixed deck contacts; the hips remain free to pump and bank.
    sealed class RiderPose
    {
        readonly Transform board, model, hips, spine, chest, head;
        readonly Transform[] left,right;
        // Save only the controlled joints so the scene can open with the rider
        // posed without accumulating offsets on Play or reset.
        public Quaternion[] Rest { get; }
        readonly Transform[] bones;
        readonly Quaternion[] from;
        Quaternion fromRotation;
        Vector3 fromHips;
        float blendTime, duration;
        public RiderPose(Animator rig, Transform deck, Transform visual, Quaternion[] bind=null)
        {
            board=deck;model=visual;
            Transform B(Bone id)=>rig.GetBoneTransform(id);
            hips=B(Bone.Hips);spine=B(Bone.Spine);chest=B(Bone.Chest);head=B(Bone.Head);
            left=new[]{B(Bone.LeftUpperLeg),B(Bone.LeftLowerLeg),B(Bone.LeftFoot),B(Bone.LeftUpperArm),B(Bone.LeftLowerArm),B(Bone.LeftHand)};
            right=new[]{B(Bone.RightUpperLeg),B(Bone.RightLowerLeg),B(Bone.RightFoot),B(Bone.RightUpperArm),B(Bone.RightLowerArm),B(Bone.RightHand)};
            bones=new[]{chest,head,left[0],left[1],left[2],left[3],left[4],
                right[0],right[1],right[2],right[3],right[4],spine};
            Rest=System.Array.ConvertAll(bones,b=>b.localRotation);
            // Existing previews store the original twelve joints without the spine.
            if(bind!=null && (bind.Length==bones.Length || bind.Length==bones.Length-1))
                bind.CopyTo(Rest,0);
            from=new Quaternion[bones.Length];
        }
        // Preserve the previous pose relative to the traveller, not the board.
        // The board rolls sideways under the arm and lies flat when mounted.
        public void Transition(Vector3 anchor,float seconds)
        {
            for(int i=0;i<bones.Length;i++)from[i]=bones[i].localRotation;
            fromRotation=model.rotation;
            fromHips=hips.position-anchor;
            blendTime=duration=seconds;
        }
        public void Blend(Vector3 anchor,float dt)
        {
            if(blendTime<=0)return;
            blendTime=Mathf.Max(0,blendTime-dt);
            float t=Mathf.SmoothStep(0,1,blendTime/duration);
            Vector3 target=Vector3.Lerp(hips.position,anchor+fromHips,t);
            model.rotation=Quaternion.Slerp(model.rotation,fromRotation,t);
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=Quaternion.Slerp(bones[i].localRotation,from[i],t);
            model.position+=target-hips.position;
        }
        void ResetBones()
        {
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=Rest[i];
        }
        static void Aim(Transform a,Transform b,Vector3 direction)
        {
            a.rotation=Quaternion.FromToRotation(b.position-a.position,direction)*a.rotation;
        }
        static void Reach(Transform a,Transform b,Transform c,Vector3 goal,Vector3 pole)
        {
            Vector3 delta=goal-a.position;
            float upper=Vector3.Distance(b.position,a.position),lower=Vector3.Distance(c.position,b.position);
            float d=Mathf.Clamp(delta.magnitude,Mathf.Abs(upper-lower)+.001f,upper+lower-.001f);
            float k=(upper*upper+d*d-lower*lower)/(2*d);
            Aim(a,b,delta.normalized*k+Vector3.ProjectOnPlane(pole,delta).normalized*Mathf.Sqrt(Mathf.Max(.00001f,upper*upper-k*k)));
            Aim(b,c,goal-b.position);
        }

        public void Carry(Vector3 feet,Quaternion facing,float step,float motion)
        {
            ResetBones();
            model.SetPositionAndRotation(feet,facing);
            var length=Vector3.Distance(left[0].position,left[1].position)+Vector3.Distance(left[1].position,left[2].position);
            float bob=(.025f-.026f*Mathf.Cos(2*step))*motion;
            model.position+=Vector3.up*(feet.y+.085f+length-.027f-bob-left[0].position.y);
            void Stride(Transform[] b,float side)
            {
                float reach=.32f*motion*Mathf.Cos(step)*side;
                float rise=.14f*motion*Mathf.Max(0,side*Mathf.Sin(step));
                var foot=b[2].rotation;
                Reach(b[0],b[1],b[2],feet+facing*new Vector3(.105f*side,.083f+rise,reach),facing*Vector3.forward);
                b[2].rotation=foot;
                if(side>0)
                    Reach(b[3],b[4],b[5],board.TransformPoint(.32f,.067f,.05f),facing*new Vector3(1,0,-.7f));
                else
                {
                    Aim(b[3],b[4],facing*new Vector3(-.16f,-1,-reach*1.55f));
                    Aim(b[4],b[5],facing*new Vector3(-.1f,-.95f,.32f-reach*1.4f));
                }
            }
            Stride(left,-1);Stride(right,1);
        }

        public void Paddle(Vector3 centre,Quaternion facing,float stroke,float motion,bool swimming)
        {
            ResetBones();
            model.rotation=facing*Quaternion.Euler(86,0,0);
            model.position+=centre+facing*new Vector3(0,swimming?-.12f:.178f,-.12f)-hips.position;
            chest.rotation=Quaternion.AngleAxis(-14,facing*Vector3.right)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(-44,facing*Vector3.right)*head.rotation;
            void Stroke(Transform[] b,float side)
            {
                float pull=side*Mathf.Cos(stroke)*motion;
                float lift=side*Mathf.Sin(stroke)*motion;
                if(swimming && side>0)
                    Reach(b[3],b[4],b[5],board.TransformPoint(-.28f,.06f,.36f),facing*Vector3.back);
                else
                {
                    Aim(b[3],b[4],facing*new Vector3(side*(.74f+.35f*motion),-.33f+.72f*lift,-.64f+pull*1.45f));
                    Aim(b[4],b[5],facing*new Vector3(side*.09f,-.88f+.92f*lift,.36f+pull));
                }
                Aim(b[0],b[1],facing*new Vector3(.13f*side,-.045f,-1));
                Aim(b[1],b[2],facing*new Vector3(.04f*side,.12f+.14f*pull,-1));
            }
            Stroke(left,-1);Stroke(right,1);
        }
        void Side(Transform[] b,float side,float edge,float load,float balance,float air,float grab,float slide)
        {
            Vector3 Foot(float x,float y,float z)=>board.TransformPoint(x,y,z);
            Vector3 Dir(float x,float y,float z)=>board.TransformDirection(x,y,z);
            var p=Foot(.045f*side,.113f,-side*.365f);
            var foot=b[2].rotation;
            Reach(b[0],b[1],b[2],p,Dir(-1,0,-side*.75f));
            b[2].rotation=Quaternion.AngleAxis(side<0?24:-9,board.up)*foot;
            Aim(b[3],b[4],Dir(-.31f-edge*.36f,-.38f+.17f*side+.38f*side*edge-.24f*load+side*balance+side*air*.76f,-side));
            Aim(b[4],b[5],Dir(-.48f+.16f*side,-.15f+.48f*side*edge+side*balance+side*air*.62f,-side*.83f));
            if(slide!=0)
            {
                // Front arm points into the descent, trailing arm counters
                // the rotation of the hips as the back leg kicks out.
                var reach=Dir(-side*slide*.69f,side*.55f-.07f,-side);
                float weight=Mathf.Abs(slide);
                Aim(b[3],b[4],Vector3.Slerp(b[4].position-b[3].position,reach,weight));
                Aim(b[4],b[5],Vector3.Slerp(b[5].position-b[4].position,reach+board.up*.24f,weight));
            }
            if(side<0 && grab>0)
            {
                var rail=Foot(-.33f,.075f,.22f);
                Reach(b[3],b[4],b[5],Vector3.Lerp(b[5].position,rail,grab),Dir(-1,0,1));
            }
        }
        public void Pose(float edge,float load,float t,float air=0,float grab=0,float slide=0)
        {
            ResetBones();
            model.localRotation=Quaternion.Euler(0,-84,0);
            model.localPosition=Vector3.zero;
            float tuck=Mathf.Max(load,.65f*air+.35f*grab);
            float hipX=Mathf.Lerp(.09f+edge*.145f,-.012f,grab);
            float hipY=Mathf.Lerp(.738f-tuck*.18f+.029f*Mathf.Sin(t*3.4f),.39f,grab);
            model.position+=board.TransformPoint(hipX+.08f*slide,hipY,-.028f+.08f*grab-.11f*Mathf.Abs(slide))-hips.position;
            // Fold from the waist so the front hand can reach the rail
            // without stretching the arm or lifting either foot.
            spine.rotation=Quaternion.AngleAxis(55*grab,board.forward)*spine.rotation;
            var twist=Quaternion.Euler(7+grab*10,28-edge*17*(1-grab)+slide*44,16+edge*16*(1-grab)+tuck*15);
            chest.rotation=board.rotation*twist*Quaternion.Inverse(board.rotation)*chest.rotation;
            head.rotation=Quaternion.AngleAxis(38+slide*14,board.up)*Quaternion.AngleAxis(-16-32*grab,board.forward)*head.rotation;
            float balance=.14f*Mathf.Sin(2.6f*t)+.07f*Mathf.Sin(4.3f*t);
            Side(left,1,edge,tuck,balance,air,grab,slide);Side(right,-1,edge,tuck,balance,air,grab,slide);
        }
    }
}
