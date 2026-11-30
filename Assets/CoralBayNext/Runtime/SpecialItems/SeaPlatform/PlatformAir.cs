using System.Collections.Generic;
using CoralBayNext.Model.Buildings;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class PlatformAir : MonoBehaviour, IBuildingItemViewPart
    {
        Transform air;
        PlatformOutline builtShape;
        List<Vector2> outline;
        WalkDryVolume volume;
        public float Height { get; private set; }
        public Vector3 Base => transform.TransformPoint(Vector3.up*.5f);
        public Vector3 Top => Base+Vector3.up*Height;

        public void ApplyItem(ItemNode item)=>Apply(item.platformOutline,item.dryHeight);

        public void Apply(PlatformOutline shape,float height)
        {
            if (!air)
            {
                air=new GameObject("Platform dry volume").transform;
                air.SetParent(transform,false);
                air.localPosition=Vector3.up*.5f;
                volume=air.gameObject.AddComponent<WalkDryVolume>();
            }
            if (volume.Footprint==null || !PlatformOutline.SameShape(builtShape,shape))
            {
                builtShape=shape?.Copy();
                outline=shape?.Sample();
                volume.Footprint=new DryFootprint(outline??corners);
            }
            SetHeight(height);
        }

        public void SetHeight(float height)
        {
            Height=Mathf.Max(.05f,height);
            var scale=new Vector3(1,Height/Mathf.Max(.0001f,transform.lossyScale.y),1);
            if (!air.localScale.Equals(scale)) air.localScale=scale;
        }

        static readonly List<Vector2> corners=new(){new(-.5f,-.5f),new(.5f,-.5f),new(.5f,.5f),new(-.5f,.5f)};
        public void DrawBounds(Camera camera)
        {
            var points=outline??corners;
            var matrix=GUI.matrix;
            var color=GUI.color;
            GUI.color=Color.cyan;
            void Line(Vector3 a,Vector3 b)
            {
                var p=camera.WorldToScreenPoint(a);var q=camera.WorldToScreenPoint(b);
                if(p.z<=0 || q.z<=0)return;
                var start=new Vector2(p.x,Screen.height-p.y);
                var delta=new Vector2(q.x-p.x,p.y-q.y);
                GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,start);
                GUI.DrawTexture(new Rect(start.x,start.y,delta.magnitude,1.5f),Texture2D.whiteTexture);
                GUI.matrix=matrix;
            }
            Vector3 Floor(Vector2 p)=>transform.TransformPoint(new Vector3(p.x,.5f,p.y));
            for(int i=0;i<points.Count;i++)
            {
                var p=Floor(points[i]);var q=Floor(points[(i+1)%points.Count]);
                Line(p+Vector3.up*Height,q+Vector3.up*Height);
                if(i%Mathf.Max(1,points.Count/4)==0)Line(p,p+Vector3.up*Height);
            }
            GUI.color=color;
        }
    }
}
