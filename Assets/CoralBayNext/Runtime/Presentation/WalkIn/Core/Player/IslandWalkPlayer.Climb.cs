using UnityEngine;


namespace CoralBayNext.Presentation
{
    public sealed partial class IslandWalkPlayer
    {
        int climbPhase;
        Vector3 climbLip,climbEnd;
        float blockedTime;
        Collider[] ladderRails;
        bool releaseLadderKey;
        bool TryClimb(bool requested,Vector3 input,float surface,bool swimming,float dt)
        {
            if(climbPhase==0)
            {
                if(!requested){releaseLadderKey=false;return false;}
                if(releaseLadderKey)return false;
                var down=swimming ? null : WalkLadder.ReachFromDeck(transform.position,input);
                var ladder=down ? down : WalkLadder.Reach(transform.position,swimming);
                if(ladder)
                {
                    climbLip=ladder.Lip;climbEnd=down ? ladder.StartPoint : ladder.Landing;
                    releaseLadderKey=true;
                    ladderRails=ladder.GetComponentsInChildren<Collider>();
                    foreach(var rail in ladderRails)Physics.IgnoreCollision(body,rail,true);
                }
                else
                {
                    if(!swimming || IsDiving || input.sqrMagnitude<.1f ||
                        surface-transform.position.y>WalkWater.SurfaceFloatDepth+.28f ||
                        !FindLedge(input,surface,out climbEnd))return false;
                    climbLip=transform.position;climbLip.y=climbEnd.y;
                }
                ExitWater();vertical=0;blockedTime=0;climbPhase=1;
            }
            var goal=climbPhase==1?climbLip:climbEnd;
            var before=transform.position;
            body.Move(Vector3.ClampMagnitude(goal-before,2.8f*dt));
            if(Vector3.Distance(transform.position,goal)<.065f)
            {
                if(++climbPhase>2) EndClimb();
            }
            else
            {
                blockedTime=Vector3.Distance(before,transform.position)<.18f*dt ? blockedTime+dt : 0;
                if(blockedTime>.3f)EndClimb();
            }
            return true;
        }
        bool FindLedge(Vector3 direction,float surface,out Vector3 goal)
        {
            goal=default;
            var forward=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            // Find the near rim first, then a landing far enough onto the surface for the capsule.
            for(float d=body.radius;d<=body.radius+1f;d+=.16f)
            {
                var probe=transform.position+forward*d;probe.y=surface+.82f;
                if(!Physics.Raycast(probe,Vector3.down,out var rim,.83f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                    rim.collider==body || rim.normal.y<.8f || rim.point.y<=surface)continue;
                probe+=forward*(body.radius+.05f);
                var landing=rim.point;
                if(Physics.Raycast(probe,Vector3.down,out var stand,.83f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    stand.normal.y>=.8f && Mathf.Abs(stand.point.y-rim.point.y)<=.18f) landing=stand.point;
                var feet=landing+Vector3.up*(body.skinWidth+.015f);
                if(Physics.CheckCapsule(feet+Vector3.up*body.radius,feet+Vector3.up*(body.height-body.radius),
                    body.radius*.94f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                goal=feet;return true;
            }
            return false;
        }
        void EndClimb()
        {
            if(ladderRails!=null && body)
                foreach(var rail in ladderRails)if(rail)Physics.IgnoreCollision(body,rail,false);
            ladderRails=null;climbPhase=0;vertical=-2;
        }
    }
}
