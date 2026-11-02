using UnityEngine;
namespace Seaside {
public static class OceanWaves {
 public const float SeaLevel=-.05f;
 public static float ShoreHeight(Vector3 world,float time){
  float x=world.x,z=world.z-25;
  float a=Mathf.Atan2(z/20.66f,x/26.86f);if(a<0)a+=Mathf.PI*2;
  float irr=Mathf.Sin(a*3+.7f)*.22f+Mathf.Sin(a*7-1.1f)*.12f;
  var inner=new Vector2(Mathf.Cos(a)*(21.72f+irr),Mathf.Sin(a)*(15.82f+irr*.7f));
  var outer=new Vector2(Mathf.Cos(a)*(32+irr),Mathf.Sin(a)*(25.5f+irr*.7f));
  var span=outer-inner;float r=Vector2.Dot(new Vector2(x,z)-inner,span)/span.sqrMagnitude;
  if(r<=0||r>=1)return 0;
  float t=time*.44f;
  float cycle=Mathf.Repeat(r*3+t*.24f+.10f*Mathf.Sin(a*7+t*.47f)+.065f*Mathf.Sin(a*19-t*.63f)+.035f*Mathf.Sin(a*31+t*.8f),1);
  float width=.12f+.025f*Mathf.Sin(a*11+t*.3f);
  float ridge=Mathf.Exp(-Mathf.Pow((cycle-.3f)/width,2));
  float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.36f,r))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,1,r)));
  return ridge*(.17f+.065f*Mathf.Sin(a*9+t*.7f)+.045f*Mathf.Sin(a*23-t*.9f))*fade;
 }
 public static float FloatingHeight(Vector3 world,float time)=>Height(world,time)+ShoreHeight(world,time);
 public static Quaternion FloatingTilt(Vector3 world,float time){const float e=.28f;float dx=FloatingHeight(world+Vector3.right*e,time)-FloatingHeight(world-Vector3.right*e,time),dz=FloatingHeight(world+Vector3.forward*e,time)-FloatingHeight(world-Vector3.forward*e,time);return Quaternion.FromToRotation(Vector3.up,Vector3.Slerp(Vector3.up,new Vector3(-dx,2*e,-dz).normalized,.65f));}
 static float Wave(Vector2 p,Vector2 direction,float length,float amplitude,float speed,float time){direction.Normalize();return Mathf.Sin(Vector2.Dot(p,direction)*(Mathf.PI*2/length)+time*speed)*amplitude;}
 public static float Height(Vector3 world,float time){var p=new Vector2(world.x,world.z);return SeaLevel+Wave(p,new Vector2(1,.32f),12,.045f,1.05f,time)+Wave(p,new Vector2(-.28f,1),7,.025f,1.55f,time)+Wave(p,new Vector2(.72f,-.69f),3.4f,.012f,2.15f,time);}
 public static Vector3 Normal(Vector3 world,float time){const float e=.16f;float l=Height(world+Vector3.left*e,time),r=Height(world+Vector3.right*e,time),b=Height(world+Vector3.back*e,time),f=Height(world+Vector3.forward*e,time);return new Vector3(l-r,2*e,b-f).normalized;}
 public static Quaternion Tilt(Vector3 world,float time,float scale=1){var n=Vector3.Slerp(Vector3.up,Normal(world,time),Mathf.Clamp01(scale));return Quaternion.FromToRotation(Vector3.up,n);}
}
}
