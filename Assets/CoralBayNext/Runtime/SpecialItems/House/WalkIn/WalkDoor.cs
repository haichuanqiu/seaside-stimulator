using UnityEngine;
namespace CoralBayNext.Presentation
{
    public sealed class WalkDoor : MonoBehaviour, IIslandInteraction
    {
        public enum Motion { Hinged, Sliding }
        public Motion motion;
        public Transform[] panels;
        public float openDistance=1.9f,closeDistance=2.5f,openAngle=100f,speed=150f,halfWidth=.65f,slideLimit=2.225f;
        Vector3[] positions;Quaternion[] rotations;float progress;int side=1;bool open;
        void Awake(){positions=new Vector3[panels.Length];rotations=new Quaternion[panels.Length];for(int i=0;i<panels.Length;i++)if(panels[i]){positions[i]=panels[i].localPosition;rotations[i]=panels[i].localRotation;}}
        void Update()
        {
            var player=IslandWalkPlayer.Active;var local=player?transform.InverseTransformPoint(player.transform.position+Vector3.up*.9f):Vector3.zero;
            bool near=player&&Mathf.Abs(local.x)<halfWidth+(open?1.1f:.65f)&&Mathf.Abs(local.y)<3f&&Mathf.Abs(local.z)<(open?closeDistance:openDistance);
            float approachSide = local.z;
            if (!near && IslandResidents.For(transform) is { } residents) near = residents.GuestAtDoor(this, out approachSide);
            if(near&&!open)side=approachSide>=0?1:-1;open=near;progress=Mathf.MoveTowards(progress,open?1:0,Time.deltaTime*speed/100f);
            for(int i=0;i<panels.Length;i++)if(panels[i])
            {
                if(motion==Motion.Hinged)panels[i].localRotation=rotations[i]*Quaternion.Euler(0,side*openAngle*progress,0);
                else {var position=positions[i];position.x=Mathf.Lerp(position.x,(i<panels.Length/2?-1:1)*slideLimit,progress);panels[i].localPosition=position;}
            }
        }

        public void ResetInteraction(InteractionReset reason)
        {
            open=false; progress=0; side=1;
            if (positions==null) return;
            for(int i=0;i<panels.Length;i++)
                if(panels[i]) panels[i].SetLocalPositionAndRotation(positions[i],rotations[i]);
        }
    }
}
