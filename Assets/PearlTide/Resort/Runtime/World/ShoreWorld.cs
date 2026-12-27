using UnityEngine;
using System.Collections.Generic;

namespace PearlResort
{
    internal sealed class ShoreWorldController
    {
        readonly IslandPlay _owner;
        internal ShoreWorldController(IslandPlay _owner) => this._owner = _owner;

        // Physical walkable surfaces only. No building IDs or save access.
        float SolidFloor(Vector3 at,float from)
        {
            float y=at.y;
            Vector3 origin=new Vector3(at.x,from+.58f,at.z);
            int count=Physics.RaycastNonAlloc(origin,Vector3.down,_owner.steps,1.86f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                var hit=_owner.steps[i];
                if(hit.normal.y<.63f || hit.point.y<=y || hit.transform.IsChildOf(_owner.transform) ||
                   hit.transform.IsChildOf(_owner.land) || !hit.transform.IsChildOf(_owner.transform.parent))continue;
                y=hit.point.y;
            }
            return y;
        }
        internal float Ground(Vector3 pos)
        {
            var ray=new Ray(new Vector3(pos.x,40,pos.z),Vector3.down);
            if(_owner.beach.Raycast(ray,out var h,150))return h.point.y;
            // Some islands only have a seabed mesh near shore. Open sea is still swimmable.
            return _owner.Outings!=null && _owner.Outings.Waters.Contains(pos)?-32f:-100f;
        }
        internal Vector3 Surface(Vector3 p)
        {
            p=WalkingSurface(p);
            p.y=Mathf.Max(-.62f,p.y);
            return p;
        }
        internal Vector3 WalkingSurface(Vector3 p)
        {
            p.y=Ground(p);
            // Physics is authoritative for edited decks, including curved walkways.
            if(p.y<1.6f)p.y=SolidFloor(p,.68f);
            return p;
        }
        internal GameObject Shape(Transform parent,Vector3 at,Vector3 size,string color,PrimitiveType type=PrimitiveType.Cube)
        {
            var o=GameObject.CreatePrimitive(type);
            o.transform.SetParent(parent,false);
            o.transform.localPosition=at;
            o.transform.localScale=size;
            IslandPlay.Destroy(o.GetComponent<Collider>());
            if(!_owner.paints.TryGetValue(color,out var mat))
            {
                ColorUtility.TryParseHtmlString("#"+color,out var tint);
                _owner.paints[color]=mat=new Material(_owner.solid){color=tint};
            }
            o.GetComponent<Renderer>().sharedMaterial=mat;
            return o;
        }
        internal void BindCrops()
        {
            var plots=_owner.data.plots;
            foreach(var plant in _owner.land.GetComponentsInChildren<GardenPlant>())
            {
                if(string.IsNullOrEmpty(plant.PlotId))continue;
                var plot=plots.Find(p=>p.id==plant.PlotId);
                if(plot==null)
                {
                    plot=new Plot{id=plant.PlotId,kind=Kind.Flower,growth=4};
                    plots.Add(plot);
                }
                plot.position=plant.transform.position;
                plot.model=plant.gameObject;
                plot.authored=true;
                plant.Bind(plot);
            }
        }

        internal GameObject Make(Plot p)
        {
            var d=_owner.designs[(int)p.kind];
            var root=new GameObject(d.label);root.transform.SetParent(_owner.transform);
            var t=root.transform;
            if(d.model)
            {
                var mesh=IslandPlay.Instantiate(p.kind==Kind.Flower&&!p.Mature?_owner.sprout:d.model,t);
                mesh.transform.localPosition=Vector3.zero;
                if(p.kind==Kind.Palm)mesh.transform.localRotation=Quaternion.identity;
                mesh.transform.localScale*=p.kind==Kind.Palm?.11f+p.growth*.2f:p.kind==Kind.Flower? .45f+p.growth*.16f:d.scale;
                if(p.Plant)
                {
                    Shape(t,new Vector3(0,-.04f,0),new Vector3(.92f,.07f,.92f),p.Watered(_owner.data.weather==2)?"604239":"BC8254",PrimitiveType.Cylinder);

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
            if(p.Plant)root.AddComponent<GardenPlant>().Bind(p);
            return root;
        }
        internal GameObject Boat()
        {
            var t=new GameObject("Launch").transform;t.SetParent(_owner.transform);
            Shape(t,Vector3.zero,new Vector3(2,.66f,4),"FFF3D3");
            Shape(t,new Vector3(0,.32f,0),new Vector3(2.05f,.13f,4.1f),"246A71");
            Shape(t,new Vector3(0,0,1.93f),new Vector3(2,.7f,2.5f),"FFF3D3",PrimitiveType.Sphere);
            Shape(t,new Vector3(0,.72f,1),new Vector3(1.6f,.8f,.42f),"599398");
            Shape(t,new Vector3(0,.2f,-2.13f),new Vector3(.65f,1,.6f),"263C48");
            return t.gameObject;
        }
        void ScatterConches()
        {
            if(_owner.data.unplaced<=0)return;
            Plot pile=_owner.data.plots.Find(p=>p.conch>0);
            for(int i=0;i<60&&_owner.data.unplaced>0;i++)
            {
                var point=_owner.spawn+Vector3.right*((i%2==0?1:-1)*(1+2*(i/2)));
                for(int z=-45;z<46;z++)
                {
                    point.z=_owner.spawn.z+z;
                    point.y=Ground(point);
                    if(point.y<.42f)continue;
                    if(point.y>1.6f)break;
                    if(_owner.data.plots.Exists(p=>_owner.GridFeature.Contains(p,point,.65f)))continue;
                    pile=new Plot{kind=Kind.Shell,position=point,conch=1};
                    _owner.data.plots.Add(pile);
                    pile.model=Make(pile);
                    _owner.data.unplaced--;
                    break;
                }
            }
            // Overflow shares a pickup. If there is no beach at all, retain the balance.
            if(pile!=null){pile.conch+=_owner.data.unplaced;_owner.data.unplaced=0;}
        }

        internal void Scatter()
        {
            foreach(var p in _owner.data.plots)if(p.kind==Kind.Shell&&p.conch==0)IslandPlay.Destroy(p.model);
            _owner.data.plots.RemoveAll(p=>p.kind==Kind.Shell&&p.conch==0);
            ScatterConches();
            var rng=new System.Random(317*_owner.data.day);
            for(int i=0;i<16;i++)
            {
                var point=_owner.spawn+Vector3.right*(i==0?2:rng.Next(-70,58));
                for(int z=-45;z<46;z++)
                {
                    point.z=_owner.spawn.z+z;
                    point.y=Ground(point);
                    if(point.y<.42f || _owner.data.plots.Exists(p=>_owner.GridFeature.Contains(p,point,1f)))continue;
                    var shell=new Plot{kind=Kind.Shell,position=point};
                    _owner.data.plots.Add(shell);
                    shell.model=Make(shell);
                    break;
                }
            }
        }
        internal void PlayGather(Plot target,string state)
        {
            _owner.route?.Clear();
            _owner.destination=_owner.actor.position;
            var dir=target.position-_owner.actor.position;
            dir.y=0;
            if(dir.sqrMagnitude>.01f)
            {
                _owner.bodyTransition.Begin(.18f);
                _owner.actor.forward=dir;
            }
            _owner.playerRig.speed=1;
            _owner.playerRig.CrossFadeInFixedTime(state,.12f,0,0);
        }
    }
}
