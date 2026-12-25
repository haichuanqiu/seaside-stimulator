using UnityEngine;
using System.Collections.Generic;

namespace PearlResort
{
    public partial class IslandPlay
    {
        Dictionary<string,Material> paints=new();
        List<Vector3> palms=new();
        GameObject preview, grid, floatBob;
        Vector3 spawn=new(-158,0,-29);
        Transform actor;
        Animator playerRig;
        readonly RaycastHit[] steps=new RaycastHit[16];
        // Physical walkable surfaces only. No building IDs or save access.
        float SolidFloor(Vector3 at,float from)
        {
            float y=at.y;
            Vector3 origin=new Vector3(at.x,from+.58f,at.z);
            int count=Physics.RaycastNonAlloc(origin,Vector3.down,steps,1.86f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=steps[i];
                if(hit.normal.y<.63f || hit.point.y<=y || hit.transform.IsChildOf(transform) ||
                   hit.transform.IsChildOf(land) || !hit.transform.IsChildOf(transform.parent))continue;
                y=hit.point.y;
            }
            return y;
        }
        float Ground(Vector3 pos)
        {
            var ray=new Ray(new Vector3(pos.x,40,pos.z),Vector3.down);
            return beach.Raycast(ray,out var h,150)?h.point.y:-100;
        }
        Vector3 Surface(Vector3 p)
        {
            p=WalkingSurface(p);
            p.y=Mathf.Max(-.62f,p.y);
            return p;
        }
        Vector3 WalkingSurface(Vector3 p)
        {
            p.y=Ground(p);
            foreach(var f in data.plots)
                if(!f.service && f.Structure && Contains(f,p))
                    p.y=Mathf.Max(p.y,f.position.y+.14f);
            // Physics is authoritative for edited decks, including curved walkways.
            if(p.y<1.6f)p.y=SolidFloor(p,.68f);
            return p;
        }
        static float Distance(Vector3 a, Vector3 b)
        {
            a.y=b.y=0;
            return Vector3.Distance(a,b);
        }
        GameObject Shape(Transform parent,Vector3 at,Vector3 size,string color,PrimitiveType type=PrimitiveType.Cube)
        {
            var o=GameObject.CreatePrimitive(type);
            o.transform.SetParent(parent,false);
            o.transform.localPosition=at;
            o.transform.localScale=size;
            Destroy(o.GetComponent<Collider>());
            if(!paints.TryGetValue(color,out var mat))
            {
                ColorUtility.TryParseHtmlString("#"+color,out var tint);
                paints[color]=mat=new Material(solid){color=tint};
            }
            o.GetComponent<Renderer>().sharedMaterial=mat;
            return o;
        }
        GameObject Make(Plot p)
        {
            var d=designs[(int)p.kind];
            var root=new GameObject(d.label);root.transform.SetParent(transform);
            var t=root.transform;
            if(d.model)
            {
                var mesh=Instantiate(p.kind==Kind.Flower&&!p.Mature?sprout:d.model,t);
                mesh.transform.localPosition=Vector3.zero;
                if(p.kind==Kind.Candle)mesh.transform.GetChild(2).gameObject.SetActive(!p.wet||data.facilities.Interaction(p)==Kind.Dinner);
                if(p.kind==Kind.Palm)mesh.transform.localRotation=Quaternion.identity;
                mesh.transform.localScale*=p.kind==Kind.Palm?.11f+p.growth*.2f:p.kind==Kind.Flower? .45f+p.growth*.16f:d.scale;
                if(data.facilities.IsFurniture(p))
                    mesh.transform.localScale=Vector3.Scale(mesh.transform.localScale,data.facilities.rules.Get(p.kind).modelScale);
                if(p.kind==Kind.Room||p.kind==Kind.Home)p.cabin=new Cabin(t){guestRoom=p.kind==Kind.Room};
                if(p.Plant)
                {
                    Shape(t,new Vector3(0,-.04f,0),new Vector3(.92f,.07f,.92f),p.Watered(data.weather==2)?"604239":"BC8254",PrimitiveType.Cylinder);

                }
            }
            else if(p.kind==Kind.Shell)
            {
                Collectible.Attach(root,null,p);
                if(p.conch>0)
                {
                    // Pearl spiral and turquoise centre, distinct from the pink scallops.
                    for(int i=0;i<18;i++)
                    {
                        float a=i*.49f,r=.29f-i*.016f;
                        var offset=new Vector3(Mathf.Cos(a)*r,.125f+.009f*i,Mathf.Sin(a)*r);
                        Shape(t,offset,Vector3.one*(.26f-.008f*i),i%3==0?"FFBD55":"FFF2CB",PrimitiveType.Sphere);
                    }
                    Shape(t,Vector3.up*.33f,Vector3.one*.14f,"48D9CD",PrimitiveType.Sphere);
                    Shape(t,Vector3.up*.86f,Vector3.one*.19f,"39E5DE").transform.localEulerAngles=new Vector3(45,0,45);
                    t.SetPositionAndRotation(p.position,Quaternion.Euler(0,p.yaw,0));
                    return root;
                }
                for(int i=-3;i<=3;i++)
                    Shape(t,new Vector3(i*.068f,.1f,0),new Vector3(.11f,.19f,.63f-Mathf.Abs(i)*.06f),
                        i%2==0?"FFF0CB":"FF9772",PrimitiveType.Sphere).transform.localRotation=Quaternion.Euler(0,i*10,0);
                Shape(t,new Vector3(0,.77f,0),Vector3.one*.11f,"FFF3A1").transform.localEulerAngles=new Vector3(45,0,45);
            }
            t.SetPositionAndRotation(p.position,Quaternion.Euler(0,p.yaw,0));
            ShoreChair.Attach(root,p,data);
            return root;
        }
        GameObject Boat()
        {
            var t=new GameObject("Launch").transform;t.SetParent(transform);
            Shape(t,Vector3.zero,new Vector3(2,.66f,4),"FFF3D3");
            Shape(t,new Vector3(0,.32f,0),new Vector3(2.05f,.13f,4.1f),"246A71");
            Shape(t,new Vector3(0,0,1.93f),new Vector3(2,.7f,2.5f),"FFF3D3",PrimitiveType.Sphere);
            Shape(t,new Vector3(0,.72f,1),new Vector3(1.6f,.8f,.42f),"599398");
            Shape(t,new Vector3(0,.2f,-2.13f),new Vector3(.65f,1,.6f),"263C48");
            return t.gameObject;
        }
        void ScatterConches()
        {
            if(data.unplaced<=0)return;
            Plot pile=data.plots.Find(p=>p.conch>0);
            for(int i=0;i<60&&data.unplaced>0;i++)
            {
                var point=spawn+Vector3.right*((i%2==0?1:-1)*(1+2*(i/2)));
                for(int z=-45;z<46;z++)
                {
                    point.z=spawn.z+z;
                    point.y=Ground(point);
                    if(point.y<.42f)continue;
                    if(point.y>1.6f)break;
                    if(data.plots.Exists(p=>Contains(p,point,.65f)))continue;
                    pile=new Plot{kind=Kind.Shell,position=point,conch=1};
                    data.plots.Add(pile);
                    pile.model=Make(pile);
                    data.unplaced--;
                    break;
                }
            }
            // Overflow shares a pickup. If there is no beach at all, retain the balance.
            if(pile!=null){pile.conch+=data.unplaced;data.unplaced=0;}
        }

        void Scatter()
        {
            foreach(var p in data.plots)if(p.kind==Kind.Shell&&p.conch==0)Destroy(p.model);
            data.plots.RemoveAll(p=>p.kind==Kind.Shell&&p.conch==0);
            ScatterConches();
            var rng=new System.Random(317*data.day);
            for(int i=0;i<16;i++)
            {
                var point=spawn+Vector3.right*(i==0?2:rng.Next(-70,58));
                for(int z=-45;z<46;z++)
                {
                    point.z=spawn.z+z;
                    point.y=Ground(point);
                    if(point.y<.42f || data.plots.Exists(p=>Contains(p,point,1f)))continue;
                    var shell=new Plot{kind=Kind.Shell,position=point};
                    data.plots.Add(shell);
                    shell.model=Make(shell);
                    break;
                }
            }
        }
        internal static void Animate(Animator rig,float speed)
        {
            if(!rig || !rig.isActiveAndEnabled)return;
            bool moving=speed>.08f;
            var current=rig.IsInTransition(0)?rig.GetNextAnimatorStateInfo(0):rig.GetCurrentAnimatorStateInfo(0);
            if(!moving && (current.IsName("pickup")||current.IsName("water")))return;
            bool running=speed>3.25f;
            string state=!moving?"idleClip":running?"runClip":"walkClip";
            // Unit-scale planted-foot speeds of HumanF Walk01 and Run01.
            rig.speed=moving?Mathf.Clamp(speed/((running?4.06f:2.28f)*rig.humanScale),.68f,1.4f):1;
            if(!current.IsName(state))rig.CrossFadeInFixedTime(state,.15f);
        }
        void PlayGather(Plot target,string state)
        {
            route?.Clear();
            destination=actor.position;
            var dir=target.position-actor.position;
            dir.y=0;
            if(dir.sqrMagnitude>.01f)
            {
                bodyTransition.Begin(.18f);
                actor.forward=dir;
            }
            playerRig.speed=1;
            playerRig.CrossFadeInFixedTime(state,.12f,0,0);
        }
    }
}
