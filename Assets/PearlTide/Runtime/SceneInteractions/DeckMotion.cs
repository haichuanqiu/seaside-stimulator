using UnityEngine;

namespace PearlTide.Presentation
{
    public interface IMovingDeck : IMovingSurface
    {
        Transform Vessel {get;}
    }

    public sealed class DeckMotion
    {
        Transform vessel;
        Vector3 pivot,previousFeet;
        Quaternion orientation;

        public void Board(Transform deck,Vector3 feet)
        {
            vessel=deck;
            if(!deck)return;
            previousFeet=feet;
            pivot=deck.position;
            orientation=deck.rotation;
        }

        public void Release()=>vessel=null;

        public bool Carry(CharacterController body,ref float yaw)
        {
            var actor=body.transform;
            bool moved=false;
            // A warp or a change of locomotion invalidates the previous support.
            if(vessel && (actor.position-previousFeet).sqrMagnitude<1f &&
                (vessel.position!=pivot || vessel.rotation!=orientation))
            {
                var turn=vessel.rotation*Quaternion.Inverse(orientation);
                body.enabled=false;
                actor.position=vessel.position+turn*(actor.position-pivot);
                actor.rotation=turn*actor.rotation;
                body.enabled=true;
                yaw+=Mathf.DeltaAngle(orientation.eulerAngles.y,vessel.eulerAngles.y);
                moved=true;
            }
            Release();
            if(Physics.SphereCast(actor.position+Vector3.up*.3f,.16f,Vector3.down,out var hit,.55f,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                var deck=hit.transform.GetComponentInParent<IMovingDeck>();
                if(deck!=null && deck.Vessel && hit.transform.IsChildOf(deck.Vessel))
                    Board(deck.Vessel,actor.position);
            }
            return moved;
        }
    }
}
