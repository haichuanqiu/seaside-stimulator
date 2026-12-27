using System.Collections.Generic;
using PearlTide.Model.Buildings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PearlTide.Presentation
{
    internal static class BuildLatticeController
    {
        internal static bool Trim(float offset,float axis,float radius,ref float lo,ref float hi)
        {
            if(Mathf.Abs(axis)<.0001f)return Mathf.Abs(offset)<=radius;
            float a=(-radius-offset)/axis,b=(radius-offset)/axis;
            lo=Mathf.Max(lo,Mathf.Min(a,b));hi=Mathf.Min(hi,Mathf.Max(a,b));
            return hi>lo;
        }

        internal static void DrawLattice(Camera sceneCamera, HouseBlockNode frame, List<HouseBlockNode> floorBlocks,
            System.Func<string, BuildingDefinition> findDefinition, float pitch)
        {
            if (!sceneCamera || frame == null || Event.current.type != EventType.Repaint) return;
            var matrix=GUI.matrix;
            var color=GUI.color;
            var rot=Quaternion.Euler(0,frame.transform.yaw,0);
            foreach(var block in floorBlocks)
            {
                if(findDefinition(block.definitionId) is not HouseBlockDefinition def)continue;
                float x=def.width*block.dimensions.x*block.transform.scale*.5f;
                float z=def.depth*block.dimensions.z*block.transform.scale*.5f;
                var center=Quaternion.Inverse(rot)*(block.transform.position-frame.transform.position);
                var axes=Quaternion.Euler(0,frame.transform.yaw-block.transform.yaw,0);
                var origin=frame.transform.position;
                origin.y=block.GroundY+.02f;
                // Clip both families of parallel guides against the local floor rectangle.
                for(int dir=0;dir<2;dir++)
                {
                    Vector3 u=dir==0?Vector3.right:Vector3.forward;
                    Vector3 v=dir==0?Vector3.forward:Vector3.right;
                    float c=Vector3.Dot(center,u);
                    int start=Mathf.FloorToInt((c-x-z)/pitch);
                    int end=Mathf.Min(start+180,Mathf.CeilToInt((c+x+z)/pitch));
                    for(int i=start;i<=end;i++)
                    {
                        Vector3 q=u*(i*pitch);
                        Vector3 off=axes*(q-center),along=axes*v;
                        float lo=-10000,hi=10000;
                        if(!Trim(off.x,along.x,x,ref lo,ref hi)||!Trim(off.z,along.z,z,ref lo,ref hi))continue;
                        var from=sceneCamera.WorldToScreenPoint(origin+rot*(q+lo*v));
                        var to=sceneCamera.WorldToScreenPoint(origin+rot*(q+hi*v));
                        if(from.z<=0||to.z<=0)continue;
                        var p=new Vector2(from.x,Screen.height-from.y);
                        var delta=new Vector2(to.x-from.x,from.y-to.y);
                        GUI.color=i==0?new Color(1,.8f,.26f,.62f):new Color(1,1,.91f,frame==block?.26f:.12f);
                        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,p);
                        GUI.DrawTexture(new Rect(p.x,p.y,delta.magnitude,1),Texture2D.whiteTexture);
                        GUI.matrix=matrix;
                    }
                }
            }
            GUI.color=color;
        }
    }
}
