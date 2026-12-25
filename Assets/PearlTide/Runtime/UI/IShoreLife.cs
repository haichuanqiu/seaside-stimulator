using UnityEngine;
namespace PearlTide.Presentation
{
    // Only a scene, a camera and outcomes cross this boundary. No layout or editor access.
    public enum ShoreRole { Pier, Reception, Suite, Home, Walkway }
    public readonly struct ShoreService
    {
        public readonly ShoreRole role;
        public readonly string key;
        public readonly Vector3 position, destination;
        public readonly float yaw;
        public ShoreService(ShoreRole role,string key,Vector3 position,float yaw,Vector3 destination)
        {
            this.role=role;this.key=key;this.position=position;this.yaw=yaw;this.destination=destination;
        }
    }
    public interface IShorePlan
    {
        void ServiceIcon(ShoreRole role,Sprite icon);
        void ReceiveServices(ShoreService[] services);
    }
    public interface IShoreLife
    {
        void Arrive(Transform land,Camera eye,Vector3 landing,string file,string title,System.Action build,System.Action<ShoreRole> prepare);
        System.Action<string> Navigate {get;set;}
        bool Occupied {get;}
        bool Started {get;}
        int Stays {get;}
        bool Opened {get;}
        Vector3 Position {get;}
        void Suspend(bool state);
        void Leave();
    }
}
