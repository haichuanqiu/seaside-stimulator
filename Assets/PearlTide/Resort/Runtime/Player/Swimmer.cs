using UnityEngine;

namespace PearlResort
{
    internal sealed class ShoreSwimmerController
    {
        readonly IslandPlay _owner;
        internal ShoreSwimmerController(IslandPlay _owner) => this._owner = _owner;

        internal void SetupInteractions()
        {
            var sensor=new GameObject("Pickup range");
            sensor.transform.SetParent(_owner.actor,false);
            sensor.AddComponent<Rigidbody>().isKinematic=true;
            var sphere=sensor.AddComponent<SphereCollider>();
            sphere.isTrigger=true;sphere.radius=2.55f;
            _owner.range=sensor.AddComponent<PickupRange>();
            _owner.range.Initialize(_owner);
            _owner.interactions=new NearbyInteractions(_owner.data,_owner.range);
            _owner.ShoreUIFeature.BindInteractions();
        }

        internal void ActivateNearby(object target=null)
        {
            if(!_owner.Ready || !_owner.CanInteract || _owner.Sliding)return;
            if(_owner.Seated)
            {
                if(IslandPlay.ReferenceEquals(target,_owner.activeSeat)) _owner.SeatInteractionFeature.StandUp();
                return;
            }
            if(_owner.interactions.TrySelect(_owner.actor.position,_owner.diving,_owner.submerged,out var choice,target))
            {
                if(_owner.data.Follower is Booking guest)
                {
                    if(choice.guest==guest)_owner.ShoreUIFeature.Talk(guest);
                    else if(choice.spot)_owner.Outings.Invite(guest,choice.spot);
                    return;
                }
                if(choice.slide)_owner.SlideInteractionFeature.StartSlide(choice.slide,false);
                else if(choice.seat)_owner.SeatInteractionFeature.SitDown(choice.seat);
                else if(choice.guest!=null)_owner.ShoreUIFeature.Talk(choice.guest);
                else if(choice.pickup)Take(choice.pickup);
                else if(choice.plot.kind is Kind.Home or Kind.Bed)_owner.ShoreUIFeature.Sleep(choice.plot);
                else _owner.PlayLoopFeature.UsePlot(choice.plot);
            }
        }

        void Take(Collectible item)
        {
            _owner.range.nearby.Remove(item);
            if(item.shell!=null){_owner.PlayLoopFeature.UsePlot(item.shell);return;}
            var r=item.reef;
            if(!_owner.Garden.sites.Remove(r))return;
            _owner.Garden.pieces[r.stock[0]]++;
            _owner.PlayLoopFeature.Receive(IslandPlay.Gain.Coral,coral:item.Kind);
            IslandPlay.Destroy(r.view);_owner.RollEcho();_owner.Save();
        }
        internal void SwimView()
        {
            Vector3 center=_owner.SwimCenter;
            float pitch=_owner.submerged||_owner.view.FirstPerson?_owner.divePitch:Mathf.Clamp(_owner.divePitch,10,67);
            var look=_owner.view.Swimming(pitch,_owner.diveYaw,out float bob);
            var forward=look*Vector3.forward;
            var point=center+look*Vector3.right*(_owner.submerged?1.08f:.6f)-forward*(_owner.submerged?3.85f:4.6f);
            if(_owner.submerged)
            {
                point.y=Mathf.Min(-.19f,point.y+.34f);
                var line=point-center;
                if(_owner.beach.Raycast(new Ray(center,line),out var hit,line.magnitude))
                    point=center+line.normalized*Mathf.Max(.1f,hit.distance-.28f);
                point.y=Mathf.Max(_owner.ShoreWorldFeature.Ground(point)+.26f,Mathf.Min(point.y,-.54f));
            }
            else point.y+=1.1f;
            point.y+=bob;
            var rotation=Quaternion.LookRotation(center+forward*3.3f-point,look*Vector3.up);
            if(_owner.view.FirstPerson)
            {
                point=center+Vector3.up*(_owner.submerged?.04f:.73f)+Vector3.up*bob;
                if(_owner.submerged)point.y=Mathf.Max(_owner.ShoreWorldFeature.Ground(point)+.18f,Mathf.Min(point.y,-.48f));
                rotation=look;
            }
            _owner.view.Visibility(_owner.view.FirstPerson||(point-center).sqrMagnitude<.5f,_owner.heldObject);
            _owner.view.Pose(point,rotation,_owner.view.FirstPerson?72:60,false);
            float clearance=Mathf.Min(-center.y,center.y-_owner.ShoreWorldFeature.Ground(center));
            float lean=_owner.submerged?Mathf.Clamp(pitch,-48,48)*Mathf.InverseLerp(.35f,1.25f,clearance):0;
            _owner.actor.rotation=Quaternion.Euler(76+lean,_owner.diveYaw,0);
            _owner.actor.position=center-_owner.actor.up*.9f;
        }
    }
}
