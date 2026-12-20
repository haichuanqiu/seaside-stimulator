using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed partial class IslandWalkPlayer
    {
        Transform movingVessel;Vector3 vesselPosition;Quaternion vesselRotation;
        void CarryWithVessel()
        {
            if(movingVessel && (movingVessel.position != vesselPosition || movingVessel.rotation != vesselRotation))
            {
                var turn=movingVessel.rotation*Quaternion.Inverse(vesselRotation);
                body.enabled=false;transform.position=movingVessel.position+turn*(transform.position-vesselPosition);body.enabled=true;
                yaw+=Mathf.DeltaAngle(vesselRotation.eulerAngles.y,movingVessel.eulerAngles.y);
            }
            if(Physics.SphereCast(transform.position+Vector3.up*.3f,.16f,Vector3.down,out var hit,.55f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var yacht=hit.transform.GetComponentInParent<YachtView>();
                movingVessel=yacht&&hit.transform.IsChildOf(yacht.Vessel)?yacht.Vessel:null;
            }
            else movingVessel=null;
            if(movingVessel){vesselPosition=movingVessel.position;vesselRotation=movingVessel.rotation;}
        }
    }
}
