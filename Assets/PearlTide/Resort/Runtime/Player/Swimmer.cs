using UnityEngine;

namespace PearlResort
{
    public partial class IslandPlay
    {
        Vector3 lastShore;
        PickupRange range;
        NearbyInteractions interactions;
        internal bool Leading => data?.Follower!=null;
        bool CanInteract => !Scrubbing && !modal && !building;
        bool ChoosingInteraction => interactions.Count > 1;

        void SetupInteractions()
        {
            var sensor=new GameObject("Pickup range");
            sensor.transform.SetParent(actor,false);
            sensor.AddComponent<Rigidbody>().isKinematic=true;
            var sphere=sensor.AddComponent<SphereCollider>();
            sphere.isTrigger=true;sphere.radius=2.55f;
            range=sensor.AddComponent<PickupRange>();
            range.Initialize(this);
            interactions=new NearbyInteractions(data,range);
            BindInteractions();
        }

        internal void PresentInteractions()
        {
            range.transform.position=diving?SwimCenter:actor.position+Vector3.up*.55f;
            interactions.Refresh(actor.position,diving,submerged,CanInteract && !Sliding,activeSeat,eye,Time.time>=slideCooldown);
            DrawInteractions();
        }

        internal bool InteractionInput(in PlayerInputFrame input)
        {
            if(!CanInteract)return false;
            if(!input.ControlHeld)interactions.Scroll(input.Scroll);
            if(!input.Interact)return false;
            ActivateNearby();
            return true;
        }

        void ActivateNearby(object target=null)
        {
            if(!Ready || !CanInteract || Sliding)return;
            if(Seated)
            {
                if(ReferenceEquals(target,activeSeat)) StandUp();
                return;
            }
            if(interactions.TrySelect(actor.position,diving,submerged,out var choice,target))
            {
                if(data.Follower is Booking guest)
                {
                    if(choice.guest==guest)Talk(guest);
                    else if(GetComponent<GuestController>().StayFor(guest)?.Invite(choice.plot)==true)
                        Toast(guest.name+" 正在去入座");
                    return;
                }
                if(choice.slide)StartSlide(choice.slide,false);
                else if(choice.seat)SitDown(choice.seat);
                else if(choice.guest!=null)Talk(choice.guest);
                else if(choice.pickup)Take(choice.pickup);
                else if(choice.plot.kind is Kind.Home or Kind.Bed)Sleep(choice.plot);
                else UsePlot(choice.plot);
            }
        }

        void Take(Collectible item)
        {
            range.nearby.Remove(item);
            if(item.shell!=null){UsePlot(item.shell);return;}
            var r=item.reef;
            if(!Garden.sites.Remove(r))return;
            Garden.pieces[r.stock[0]]++;
            Receive(Gain.Coral,coral:item.Kind);
            Destroy(r.view);RollEcho();Save();
        }

        Vector3 SwimCenter=>submerged?diver:new Vector3(diver.x,-.28f,diver.z);
        void SwimView()
        {
            Vector3 center=SwimCenter;
            float pitch=submerged||view.FirstPerson?divePitch:Mathf.Clamp(divePitch,10,67);
            var look=view.Swimming(pitch,diveYaw,out float bob);
            var forward=look*Vector3.forward;
            var point=center+look*Vector3.right*(submerged?1.08f:.6f)-forward*(submerged?3.85f:4.6f);
            if(submerged)
            {
                point.y=Mathf.Min(-.19f,point.y+.34f);
                var line=point-center;
                if(beach.Raycast(new Ray(center,line),out var hit,line.magnitude))
                    point=center+line.normalized*Mathf.Max(.1f,hit.distance-.28f);
                point.y=Mathf.Max(Ground(point)+.26f,Mathf.Min(point.y,-.54f));
            }
            else point.y+=1.1f;
            point.y+=bob;
            var rotation=Quaternion.LookRotation(center+forward*3.3f-point,look*Vector3.up);
            if(view.FirstPerson)
            {
                point=center+Vector3.up*(submerged?.04f:.73f)+Vector3.up*bob;
                if(submerged)point.y=Mathf.Max(Ground(point)+.18f,Mathf.Min(point.y,-.48f));
                rotation=look;
            }
            view.Visibility(view.FirstPerson||(point-center).sqrMagnitude<.5f,heldObject);
            view.Pose(point,rotation,view.FirstPerson?72:60,false);
            float clearance=Mathf.Min(-center.y,center.y-Ground(center));
            float lean=submerged?Mathf.Clamp(pitch,-48,48)*Mathf.InverseLerp(.35f,1.25f,clearance):0;
            actor.rotation=Quaternion.Euler(76+lean,diveYaw,0);
            actor.position=center-actor.up*.9f;
        }

    }
}
