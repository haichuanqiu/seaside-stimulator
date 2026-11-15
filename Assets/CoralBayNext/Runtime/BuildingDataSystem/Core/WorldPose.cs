using UnityEngine;
namespace CoralBayNext.Model
{
    public readonly struct WorldPose
    {
        public readonly Vector3 Position;
        public readonly float Yaw,Scale;
        public WorldPose(Vector3 position,float yaw,float scale){Position=position;Yaw=yaw;Scale=scale;}
        public Vector3 Point(Vector3 local)=>Position+Quaternion.Euler(0,Yaw,0)*(local*Scale);
        public Vector3 InversePoint(Vector3 world)=>Quaternion.Euler(0,-Yaw,0)*(world-Position)/Scale;
        public static WorldPose Identity=>new WorldPose(Vector3.zero,0,1);
    }
}
