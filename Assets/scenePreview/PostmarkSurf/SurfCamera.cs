using UnityEngine;
using static UnityEngine.Mathf;

namespace Postmark.Surf
{
    // Smooth the boom relative to the surfer. Interpolating world coordinates
    // lets the travelling lip overtake the camera between frames.
    sealed class SurfCamera
    {
        Vector3 focusOffset, boom;
        float lift, anchorY;

        public void Follow(Camera view,SurfWater water,float clock,Vector3 point,SurfSession.Activity mode,
            int preset,float yaw,float pitch,float q,float speed,float lean,float air,float lowerFace,float dt,bool snap)
        {
            bool riding=mode==SurfSession.Activity.Ride;
            bool walking=mode==SurfSession.Activity.Carry;
            Vector3 focus,offset;
            float fov;
            if(riding)
            {
                float tuck=SmoothStep(0,1,InverseLerp(7.8f,6.8f,q));
                focus=new Vector3(-.28f,1.14f,0);
                offset=new Vector3(6.89f,1.27f,3.68f+.76f*tuck);
                fov=54+Clamp(speed-7,0,5);
                if(preset==1){focus=new Vector3(-.42f,.88f,.12f);offset=new Vector3(4.7f,1.06f,3.45f);fov=65;}
                if(preset==2){focus=new Vector3(1.4f,.68f,0);offset=new Vector3(9,6.8f,16);fov=44;}
                // Keep the breaking lip and the landing in view during an aerial.
                focus.y-=air*(preset==2?1.15f:.8f);
                offset+=preset==2 ? Vector3.up*air : new Vector3(-1.1f,1.45f,-.28f)*air;
                fov-=air*3;
                offset=Quaternion.AngleAxis(yaw,Vector3.up)*offset;
                offset.y+=new Vector2(offset.x,offset.z).magnitude*Sin(pitch*Deg2Rad);
            }
            else
            {
                focus=Vector3.up*(walking?1.04f:.54f);
                float distance=preset==1?3.45f:preset==2?9.6f:5.25f;
                offset=focus+Quaternion.Euler(Min(74,pitch+(preset==2?14:0)),yaw,0)*Vector3.back*distance;
                fov=preset==1?63:56;
            }

            float blend=snap?1:1-Exp(-dt*7.5f);
            focusOffset=Vector3.Lerp(focusOffset,focus,blend);
            // Slerp around the player on takeoff instead of passing through them.
            boom=Vector3.Slerp(boom,offset,blend);
            // Step height changes on mounting, not the eye. Filter only the
            // vertical anchor so we never fall behind a fast-moving lip.
            anchorY=snap?point.y:Lerp(anchorY,point.y,1-Exp(-dt*(riding?13:8)));
            var anchor=new Vector3(point.x,anchorY,point.z);
            Vector3 target=anchor+focusOffset;
            Vector3 eye=anchor+boom;
            // In the barrel the topmost water at the player is the ceiling.
            // Keep the camera on the open side, looking back into the tube.
            if(riding && water!=null)
            {
                float t=SurfWater.NearbyTime(point,clock);
                float age=SurfLine.Age(point.x,t);
                float barrel=SmoothStep(0,1,InverseLerp(-8,-5,age))*(1-SmoothStep(0,1,InverseLerp(6,9,age)));
                eye.z=Lerp(eye.z,Max(eye.z,SurfLine.Crest(eye.x,t)+5.35f),barrel);
            }
            float needed=0, eyeClearance=0;
            if(water!=null)
            {
                // Check the interpolated eye itself, plus the sightline in free
                // movement. A terrain ray alone cannot see the displaced ocean.
                int probes=riding?1:6;
                for(int i=probes;i>=1;i--)
                {
                    float fraction=i/(float)probes;
                    Vector3 sample=Vector3.Lerp(target,eye,fraction);
                    float floor=Max(water.Height(sample,clock,true,i==probes?0:lowerFace),water.Ground(sample));
                    float clearance=Lerp(.08f,.78f,fraction);
                    float rise=(floor+clearance-sample.y)/Max(.45f,fraction);
                    if(i==probes)eyeClearance=Max(0,rise);
                    else needed=Max(needed,Min(3.6f,rise));
                }
            }
            // Rise immediately to clear a crest, ease back after it passes.
            lift=Max(eyeClearance,snap?needed:Lerp(lift,needed,1-Exp(-dt*(needed>lift?12:4.8f))));
            eye.y+=lift;
            view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye)*Quaternion.Euler(0,0,-lean*2));
            view.fieldOfView=Lerp(view.fieldOfView,fov,blend);
        }
    }
}
