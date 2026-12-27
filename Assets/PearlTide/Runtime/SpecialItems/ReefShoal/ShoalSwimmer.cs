using UnityEngine;
using UnityEngine.Rendering;

namespace PearlTide.Presentation
{
    // Only one physics sampler runs at a time. The arrays live with the school,
    // never in the save and never one set per fish.
    [DisallowMultipleComponent]
    public sealed class ShoalSwimmer : MonoBehaviour
    {
        public Mesh fish;
        public Material skin;
        public float size=.4f;
        public GameObject marker;
        const int Count=9;
        readonly Matrix4x4[] matrices=new Matrix4x4[Count];
        readonly Quaternion[] facing=new Quaternion[Count];
        static int revision, bakedFrame=-1;
        static bool editing;
        static Camera viewer;
        static int cameraFrame=-1;
        static readonly Plane[] planes=new Plane[6];
        int seen,seed;
        float wakeAt,clock,nextUpdate,lastUpdate;
        bool ready;
        Vector3 anchor;
        ShoalWater water;
        ShoalRoute route;
        RenderParams draw;
        Material instance;
        bool instancing;

        public static void LayoutChanged()=>revision++;
        internal static void Editing(bool value)
        {
            if(editing==value)return;
            editing=value;
            LayoutChanged();
        }

        public void Setup(GameObject source,int randomSeed)
        {
            fish=source.GetComponent<MeshFilter>().sharedMesh;
            skin=source.GetComponent<MeshRenderer>().sharedMaterial;
            size=ModelScale(fish);
            seed=randomSeed;
        }

        public static float ModelScale(Mesh mesh)=>Mathf.Min(1,.38f/Mathf.Max(.01f,mesh.bounds.size.z));

        void OnEnable()
        {
            ready=false;
            water=null;route=null;
            seen=revision-1;
        }

        void OnDisable()
        {
            if(instance)Destroy(instance);
            instance=null;
            water=null;route=null;
        }

        void Prepare()
        {
            instancing=SystemInfo.supportsInstancing;
            if(instancing && !skin.enableInstancing)
            {
                instance=new Material(skin){enableInstancing=true,hideFlags=HideFlags.DontSave};
            }
            draw=new RenderParams(instance?instance:skin)
            {
                shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                lightProbeUsage=LightProbeUsage.Off,layer=gameObject.layer
            };
            ready=true;
        }

        void LateUpdate()
        {
            if(!fish || !skin)return;
            if(marker && marker.activeSelf!=editing)marker.SetActive(editing);
            // In the builder the three-fish proxy stays under the cursor,
            // with one selectable collider. No baking during a drag.
            if(editing)return;

            var home=transform.position;
            home.y=WalkWater.MeanSeaLevel;
            if(seen!=revision || (home-anchor).sqrMagnitude>.001f)
            {
                anchor=home;seen=revision;
                wakeAt=Time.unscaledTime+.12f;
                water=null;route=null;
            }
            if(cameraFrame!=Time.frameCount)
            {
                cameraFrame=Time.frameCount;
                viewer=Camera.main;
                if(viewer)GeometryUtility.CalculateFrustumPlanes(viewer,planes);
            }
            if(!viewer)return;
            var bounds=new Bounds(anchor-Vector3.up*2.5f,new Vector3(15,7,15));
            float distance=(viewer.transform.position-anchor).sqrMagnitude;
            if(distance>48*48 || !GeometryUtility.TestPlanesAABB(planes,bounds))return;
            if(route==null)
            {
                if(Time.unscaledTime<wakeAt || bakedFrame==Time.frameCount)return;
                bakedFrame=Time.frameCount;
                water??=new ShoalWater(gameObject.scene,anchor);
                water.Bake(192);
                if(!water.Ready)return;
                if(water.Start<0){wakeAt=float.PositiveInfinity;return;}
                int key=seed==0?Mathf.RoundToInt(anchor.x*53)^Mathf.RoundToInt(anchor.z*743):seed;
                route=new ShoalRoute(water,key);
                if(!ready)Prepare();
                lastUpdate=nextUpdate=Time.time;
                for(int i=0;i<Count;i++)facing[i]=Quaternion.identity;
            }
            if(Time.time>=nextUpdate)
            {
                float dt=Mathf.Clamp(Time.time-lastUpdate,0,.15f);
                lastUpdate=Time.time;
                nextUpdate=lastUpdate+(distance<144?0:distance<625?.048f:.105f);
                clock+=dt;
                route.Move(dt*(.99f+.18f*Mathf.Sin(clock*.73f)));
                for(int i=0;i<Count;i++)
                {
                    var p=route.Fish(i,clock,out var dir);
                    if(dir.sqrMagnitude>.00001f)
                    {
                        // Keep an upright body during dives, including vertical cells.
                        var heading=new Vector3(dir.x,0,dir.z);
                        if(heading.sqrMagnitude<.0001f)
                            heading=Vector3.ProjectOnPlane(facing[i]*Vector3.forward,Vector3.up);
                        var target=Quaternion.LookRotation(heading.normalized+Vector3.up*(dir.y*1.7f));
                        facing[i]=dt==0?target:Quaternion.RotateTowards(facing[i],target,dt*200);
                    }
                    matrices[i]=Matrix4x4.TRS(p,facing[i],Vector3.one*(size*(.81f+.06f*(i%4))));
                }
            }
            draw.worldBounds=bounds;
            if(instancing)Graphics.RenderMeshInstanced(draw,fish,0,matrices);
            else for(int i=0;i<Count;i++)Graphics.RenderMesh(draw,fish,0,matrices[i]);
        }
    }
}
