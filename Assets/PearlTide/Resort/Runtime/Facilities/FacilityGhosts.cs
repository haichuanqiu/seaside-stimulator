using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PearlResort
{
    internal sealed class FacilityGhosts:IDisposable
    {
        readonly Facilities world;
        readonly Transform root;
        public FacilityGhosts(Facilities f)
        {
            world=f;root=new GameObject("Facility guides").transform;
            world.Changed+=Refresh;Refresh();
        }
        void Refresh()
        {
            foreach(Transform t in root)Object.Destroy(t.gameObject);
            foreach(var f in world.store.buildings)for(int i=0;i<Facilities.Count(f);i++)Slot(f,i);
            foreach(var f in world.store.plans)for(int i=0;i<4;i++)Slot(f,i);
        }
        void Slot(Facility f,int i)
        {
            if(world.Get(f.slots[i])!=null)return;
            var item=world.rules.Get(world.Example(f,i));var prefab=item.design.model;
            var go=Object.Instantiate(prefab,world.Spot(f,i),Quaternion.Euler(0,world.Rotation(f,i),0),root);
            go.transform.localScale=Vector3.Scale(go.transform.localScale,item.modelScale);
            foreach(var light in go.GetComponentsInChildren<Light>())light.enabled=false;
            foreach(var collider in go.GetComponentsInChildren<Collider>())collider.enabled=false;
            foreach(var renderer in go.GetComponentsInChildren<Renderer>())
            {
                var materials=renderer.sharedMaterials;
                for(int j=0;j<materials.Length;j++)materials[j]=world.rules.ghost;
                renderer.sharedMaterials=materials;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        public void Dispose(){world.Changed-=Refresh;if(root)Object.Destroy(root.gameObject);}
    }
}