using UnityEngine;

namespace PearlTide.Presentation
{
    internal sealed class IslandWalkPlayerClimbController
    {
        readonly IslandWalkPlayer _owner;
        internal IslandWalkPlayerClimbController(IslandWalkPlayer _owner) => this._owner = _owner;

        Vector3 climbLip,climbEnd;
        float blockedTime;
        Collider[] ladderRails;
        bool releaseLadderKey;
        internal bool TryClimb(bool requested,Vector3 input,float surface,bool swimming,float dt)
        {
            if(_owner.climbPhase==0)
            {
                if(!requested){releaseLadderKey=false;return false;}
                if(releaseLadderKey)return false;
                var down=swimming ? null : WalkLadder.ReachFromDeck(_owner.transform.position,input);
                var ladder=down ? down : WalkLadder.Reach(_owner.transform.position,swimming);
                if(ladder)
                {
                    climbLip=ladder.Lip;climbEnd=down ? ladder.StartPoint : ladder.Landing;
                    releaseLadderKey=true;
                    ladderRails=ladder.GetComponentsInChildren<Collider>();
                    foreach(var rail in ladderRails)Physics.IgnoreCollision(_owner.body,rail,true);
                }
                else
                {
                    if(!swimming || _owner.IsDiving || input.sqrMagnitude<.1f ||
                        surface-_owner.transform.position.y>WalkWater.SurfaceFloatDepth+.28f ||
                        !FindLedge(input,surface,out climbEnd))return false;
                    climbLip=_owner.transform.position;climbLip.y=climbEnd.y;
                }
                _owner.ExitWater();_owner.vertical=0;blockedTime=0;_owner.climbPhase=1;
            }
            var goal=_owner.climbPhase==1?climbLip:climbEnd;
            var before=_owner.transform.position;
            _owner.body.Move(Vector3.ClampMagnitude(goal-before,2.8f*dt));
            if(Vector3.Distance(_owner.transform.position,goal)<.065f)
            {
                if(++_owner.climbPhase>2) EndClimb();
            }
            else
            {
                blockedTime=Vector3.Distance(before,_owner.transform.position)<.18f*dt ? blockedTime+dt : 0;
                if(blockedTime>.3f)EndClimb();
            }
            return true;
        }
        bool FindLedge(Vector3 direction,float surface,out Vector3 goal)
        {
            goal=default;
            var forward=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            // Find the near rim first, then a landing far enough onto the surface for the capsule.
            for(float d=_owner.body.radius;d<=_owner.body.radius+1f;d+=.16f)
            {
                var probe=_owner.transform.position+forward*d;probe.y=surface+.82f;
                if(!Physics.Raycast(probe,Vector3.down,out var rim,.83f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                    rim.collider==_owner.body || rim.normal.y<.8f || rim.point.y<=surface)continue;
                probe+=forward*(_owner.body.radius+.05f);
                var landing=rim.point;
                if(Physics.Raycast(probe,Vector3.down,out var stand,.83f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                    stand.normal.y>=.8f && Mathf.Abs(stand.point.y-rim.point.y)<=.18f) landing=stand.point;
                var feet=landing+Vector3.up*(_owner.body.skinWidth+.015f);
                if(Physics.CheckCapsule(feet+Vector3.up*_owner.body.radius,feet+Vector3.up*(_owner.body.height-_owner.body.radius),
                    _owner.body.radius*.94f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                goal=feet;return true;
            }
            return false;
        }
        internal void EndClimb()
        {
            if(ladderRails!=null && _owner.body)
                foreach(var rail in ladderRails)if(rail)Physics.IgnoreCollision(_owner.body,rail,false);
            ladderRails=null;_owner.climbPhase=0;_owner.vertical=-2;
        }
    }
}
