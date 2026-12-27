using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PearlResort
{
    internal sealed class IslandCruise : IDisposable
    {
        readonly IslandPlay game;
        readonly FishingWaters waters;
        readonly Transform boat;
        GameObject display;
        Vector3 viewPoint;
        int site;
        float side;

        public IslandCruise(IslandPlay game,FishingWaters waters)
        {
            this.game=game;
            this.waters=waters;
            waters.Survey();
            var art=Resources.Load<SeaLifeArt>("PearlResort/SeaLife");
            boat=Object.Instantiate(art.sailboat,waters.Port,Quaternion.identity,game.transform).transform;
            foreach(var col in boat.GetComponentsInChildren<Collider>())col.enabled=false;
            foreach(var sign in boat.GetComponentsInChildren<TextMesh>())sign.gameObject.SetActive(false);
            if(boat.TryGetComponent<PearlTide.Presentation.YachtView>(out var helm))helm.enabled=false;
            boat.localScale=Vector3.one*.8f;
        }

        public IEnumerable<Quaternion> Travel(int destination,Func<bool> skip)
        {
            var course=waters.Course(boat.position,waters.stops[destination]);
            float duration=Mathf.Clamp(course.Length/18,4,95);
            for(float t=0;;t+=Time.unscaledDeltaTime)
            {
                float u=skip()?1:Mathf.Clamp01(t/duration);
                Vector3 p=course.Sample(u);
                Vector3 aim=course.Sample(u+.003f)-course.Sample(u-.003f);
                if(aim.sqrMagnitude>.0001f)
                    boat.rotation=Quaternion.Slerp(boat.rotation,Quaternion.LookRotation(aim),u==0 || u>=1?1:Time.unscaledDeltaTime*6);
                boat.position=p;
                Board();
                var camera=game.eye.transform;
                camera.position=boat.TransformPoint(8,7,-18);
                camera.LookAt(boat.TransformPoint(0,0,3));
                yield return boat.rotation;
                if(u>=1)break;
            }
        }

        public void Arrive(int stop,bool perform)
        {
            site=stop;
            side=UnityEngine.Random.value<.5f?-1:1;
            viewPoint=boat.position+boat.forward*11;
            if(stop==0)
            {
                if(waters.Coast.HasValue)
                {
                    viewPoint=waters.Coast.Value;
                    boat.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(viewPoint-boat.position,Vector3.up));
                    Board();
                }
            }
            else if(perform)
            {
                var art=Resources.Load<SeaLifeArt>("PearlResort/SeaLife");
                if(!art)return;
                if(stop==1 && art.whale)
                {
                    display=Object.Instantiate(art.whale,viewPoint,boat.rotation);
                    var body=display.GetComponentInChildren<Renderer>();
                    if(body)display.transform.localScale*=5/Mathf.Max(.1f,body.bounds.size.magnitude);
                }
                if(stop==2)
                {
                    display=new GameObject("银色风暴");
                    display.transform.position=viewPoint-Vector3.up*2;
                    display.AddComponent<LagoonSchool>().Setup(art.tuna,UnityEngine.Random.Range(1,10000));
                }
            }
        }
        void Board()
        {
            game.actor.SetPositionAndRotation(boat.TransformPoint(0,1.15f,-3.25f),boat.rotation);
            if(game.data.Follower!=null)game.data.Follower.position=boat.TransformPoint(1.1f,1.15f,-3.15f);
        }
        public Vector3 Landing=>site==0 ? waters.stops[0]+boat.forward*1.5f : boat.position+boat.right*3.5f;
        public Quaternion Heading=>boat.rotation;
        public void Present(float t)
        {
            var camera=game.eye.transform;
            camera.position=boat.TransformPoint(5,site==2?10:4,-8);
            camera.LookAt(viewPoint+Vector3.up*(site==2?-2:1.5f));
            if(site==1 && display)
            {
                float x=t*2-1;
                display.transform.SetPositionAndRotation(viewPoint+boat.right*(side*x*6)+Vector3.up*(3-7*x*x),
                    Quaternion.LookRotation(boat.right*(side*6)-Vector3.up*(14*x)));
            }
        }
        public void Depart()
        {
            if(display)Object.Destroy(display);
            display=null;
        }
        public void Dispose()
        {
            Depart();
            if(!boat)return;
            if(Application.isPlaying)Object.Destroy(boat.gameObject);
            else Object.DestroyImmediate(boat.gameObject);
        }
    }
}
