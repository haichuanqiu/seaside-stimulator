using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
using System.Linq;

namespace Tidelight.Editor
{
    public static class MakeIsland
    {
        const string Root="Assets/Tidelight/", Art="Assets/CoralBayNext/";
        static T Read<T>(string path) where T:Object => AssetDatabase.LoadAssetAtPath<T>(path);
        static T Own<T>(T data,string file) where T:Object
        {
            var old=Read<T>(Root+file);
            if(old){Object.DestroyImmediate(data);return old;}
            AssetDatabase.CreateAsset(data,Root+file);
            return data;
        }
        static GameObject Visual(string path)
        {
            var go=Object.Instantiate(Read<GameObject>(path));
            go.name=System.IO.Path.GetFileNameWithoutExtension(path);
            foreach(var c in go.GetComponentsInChildren<MonoBehaviour>(true).Reverse())
                if(c && !c.GetType().Namespace.StartsWith("UnityEngine."))Object.DestroyImmediate(c);
            foreach(var c in go.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(c);
            return go;
        }
        static void ClearWildReefs(Transform world)
        {
            foreach(var path in new[]{"Shallow coral gardens","Crescent outer reefs","Crescent reef slopes","Shore rocks and coral/Coral_09"})
            {
                var group=world.Find(path);
                if(group)Object.DestroyImmediate(group.gameObject);
            }
        }
        static GameObject Model(string name)
        {
            string path=Art+"Prefabs/"+name+".prefab";
            if(name.StartsWith("casual"))path=AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets(name+" t:Prefab")[0]);
            var obj=Visual(path);
            if(name=="SeaHouse")FitInterior(obj);
            if(name.StartsWith("casual"))
            {
                var rig=obj.GetComponentInChildren<Animator>();
                rig.runtimeAnimatorController=Read<RuntimeAnimatorController>(Root+"ShoreMotion.controller");
                rig.applyRootMotion=false;
            }
            var baked=PrefabUtility.SaveAsPrefabAsset(obj,Root+name+".prefab");
            Object.DestroyImmediate(obj);
            return baked;
        }
        static void FitInterior(GameObject house)
        {
            // The villa is placed at 0.49 scale. Fit the opening in metres, before baking.
            const float scale=.49f;
            foreach(var r in house.GetComponentsInChildren<MeshRenderer>())
            {
                bool header=r.name=="East door header";
                if(!header&&!r.name.StartsWith("East wall"))continue;
                var t=r.transform;
                var size=r.bounds.size;
                var pos=r.bounds.center;
                var target=size;
                if(header)
                {
                    target.y=r.bounds.max.y-4.94f;
                    target.z=2.6f;
                    pos.y=4.94f+target.y*.5f;
                }
                else
                {
                    target.z=2.6f;
                    pos.z=Mathf.Sign(pos.z)*2.6f;
                }
                t.localScale=Vector3.Scale(t.localScale,new Vector3(1,target.y/size.y,target.z/size.z));
                t.position+=pos-r.bounds.center;
            }
            void Attach(string name,Vector3 pos,float factor)
            {
                var t=Visual(Art+"Prefabs/"+name+".prefab").transform;
                t.SetParent(house.transform,false);
                t.localPosition=pos/scale;
                t.localRotation=Quaternion.Euler(0,-90,0);
                t.localScale=Vector3.one*(factor/scale);
            }
            Attach("villa-entry-door",new Vector3(2.205f,1.29f,0),.95f);
            Attach("Bed",new Vector3(-1.08f,.13f,.43f),.72f);
        }
        [Serializable] class Layout { public Item[] nodes; }
        [Serializable] class Item { public string itemId; public PoseData transform; }
        [Serializable] class PoseData { public Vector3 position; public float yaw,scale; }
        [MenuItem("Tidelight/Create first island")]
        public static void Create()
        {
            var active=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(active.isDirty || Application.isPlaying)throw new Exception("Save the current scene before baking.");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var world=Visual(Art+"Prefabs/Environments/CrescentEnvironment.prefab");
            ClearWildReefs(world.transform);
            var run=new GameObject("Moon Island").AddComponent<IslandPlay>();
            var terrain=world.GetComponentsInChildren<MeshFilter>().First(m=>m.name=="Sand spit and reef shelf");
            run.beach=terrain.gameObject.AddComponent<MeshCollider>();
            run.beach.sharedMesh=terrain.sharedMesh;
            run.ocean=world.GetComponentsInChildren<Renderer>().First(m=>m.name=="GoodWater Ocean");
            run.shoreline=Read<Texture2D>(AssetDatabase.GUIDToAssetPath("b391508fdd08f8842bdc9af1de574e5b"));
            run.sun=world.GetComponentsInChildren<Light>(true).First(m=>m.name=="Sun");
            foreach(var light in world.GetComponentsInChildren<Light>(true))light.enabled=light==run.sun;
            RenderSettings.sun=run.sun;
            RenderSettings.skybox=Read<Material>(AssetDatabase.GUIDToAssetPath("bb02c19491184e5429c11ee19b756671"));
            var trees=new GameObject("Shore grove");
            var layout=JsonUtility.FromJson<Layout>(Read<TextAsset>(Art+"Data/ArrivalIslands/crescent-layout.json").text);
            int palmIndex=0;
            foreach(var node in layout.nodes)
            {
                if(node.itemId!="crescent-palm" && !node.itemId.StartsWith("reef-rock-"))continue;
                if(node.itemId=="crescent-palm" && palmIndex++%8!=2)continue;
                var t=Visual(Art+"Prefabs/"+node.itemId+".prefab").transform;
                t.SetParent(trees.transform);
                t.SetPositionAndRotation(node.transform.position,Quaternion.Euler(0,node.transform.yaw,0));
                t.localScale*=node.transform.scale;
            }
            var cam=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));
            cam.tag="MainCamera";
            run.eye=cam.GetComponent<Camera>();
            run.eye.fieldOfView=46;
            run.eye.farClipPlane=1800;
            var urp=run.eye.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing=urp.requiresDepthTexture=urp.requiresColorTexture=true;
            cam.transform.SetPositionAndRotation(new Vector3(-160,14,-46),Quaternion.Euler(32,0,0));
            run.solid=Own(new Material(Shader.Find("Universal Render Pipeline/Lit")),"Sea Glass.mat");
            run.player=Model("casual_Female_K");
            run.visitor=Model("casual_Male_G");
            run.sprout=Model("hibiscus-seedling");
            var house=Model("SeaHouse");
            Design D(string label,int cost,int w,int d,float scale,string icon,GameObject model=null)
                => new Design{label=label,cost=cost,width=w,depth=d,scale=scale,model=model,
                    icon=Read<Texture2D>(Art+"Art/UI/ItemThumbnails/"+icon+".png")};
            run.designs=new[]{
                D("私人住宅",1200,4,4,.49f,"sea-house",house),
                D("客运码头",800,2,3,1,"arrival-dock"),
                D("欢迎大厅",1400,4,4,1,"house-block-pavilion"),
                D("海景客房",1600,4,4,.49f,"sea-house-open",house),
                D("遮阳伞",180,1,1,1,"sun-umbrella",Model("sun-umbrella")),
                D("躺椅",120,1,1,1,"sun-lounger",Model("sun-lounger")),
                D("朱槿",0,1,1,1,"hibiscus",Model("hibiscus")),
                D("贝壳",0,1,1,1,""),
                D("椰树",0,2,2,1,"palm-tree",Read<GameObject>(Root+"Coconut.prefab"))};
            world.GetComponentInChildren<UnityEngine.Rendering.Volume>(true).sharedProfile=Read<UnityEngine.Rendering.VolumeProfile>(Root+"MoonLight.asset");
            run.icons=new[]{"Hammer","Book","Cottage","Coin","Sunrise","Parasol","Bed"}.Select(n=>Read<Texture2D>(Art+"Art/UI/"+n+".png")).ToArray();
            var ui=run.gameObject.AddComponent<UIDocument>();
            ui.panelSettings=Own(ScriptableObject.CreateInstance<PanelSettings>(),"Shore.asset");
            ui.panelSettings.themeStyleSheet=Read<ThemeStyleSheet>(Root+"Shore.tss");
            ui.panelSettings.scaleMode=PanelScaleMode.ScaleWithScreenSize;
            ui.panelSettings.referenceResolution=new Vector2Int(1440,840);
            ui.panelSettings.match=.6f;
            ui.visualTreeAsset=Read<VisualTreeAsset>(Root+"Shore.uxml");
            run.copy=Read<TextAsset>(Root+"Words.json");
            EditorUtility.SetDirty(ui.panelSettings);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene,Root+"MoonIsland.unity");
        }
    }
}
