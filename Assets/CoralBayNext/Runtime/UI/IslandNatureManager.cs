using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace CoralBayNext.Presentation
{
    public sealed class IslandNatureManager : MonoBehaviour
    {
        [Serializable] public sealed class Progress {public List<string> discovered=new List<string>();}
        public IslandController islands;
        public event Action Changed;
        public ArrivalIslandDefinition Island {get;private set;}
        public Progress CurrentProgress {get;private set;}
        public NatureDiscoveryPoint[] Sites {get;private set;}=Array.Empty<NatureDiscoveryPoint>();
        public IslandEnvironmentManager EnvironmentManager {get;private set;}
        Transform root;
        IslandNatureProfile profile;
        readonly List<GameObject> spawnedFish=new List<GameObject>();
        string path;
        float nextCheck,observedTime;
        string observing;
        public string LastDiscovery {get;private set;}
        public float LastDiscoveryUntil {get;private set;}
        public static Progress Read(ArrivalIslandDefinition island)
        {
            var file=SavePath(island.islandId);if(!File.Exists(file))return new Progress();
            var progress=JsonUtility.FromJson<Progress>(File.ReadAllText(file));
            if(progress==null||progress.discovered==null)throw new InvalidDataException(GameText.Get("IslandNatureManager.Read.message"));return progress;
        }
        static string SavePath(string id)=>Path.Combine(IslandSaveSlot.Root,"Nature",Uri.EscapeDataString(id)+".json");
        public void Load(ArrivalIslandDefinition island,Transform islandRoot,Progress progress)
        {
            Island=island;CurrentProgress=progress;root=islandRoot;path=SavePath(island.islandId);observing=null;observedTime=0;LastDiscovery=null;
            EnvironmentManager=islandRoot.GetComponent<IslandEnvironmentManager>();profile=EnvironmentManager?null:islandRoot.GetComponentInChildren<IslandNatureProfile>(true);Sites=EnvironmentManager?EnvironmentManager.GetFishSchools():profile?profile.GetSites():Array.Empty<NatureDiscoveryPoint>();var ids=new HashSet<string>();
            foreach(var site in Sites)
            {
                if(site==null||string.IsNullOrWhiteSpace(site.id)||!ids.Add(site.id)||!site.fishPrefab)throw new InvalidOperationException("自然资源发现点配置无效："+island.islandId);
                if (site.GetComponentInChildren<FishSchoolVisual>(true)) continue;
                int count=Mathf.Clamp(site.fishCount,1,100);
                for(int i=0;i<count;i++)
                {
                    float angle=i*2.399963f,radius=i==0?0:site.radius*Mathf.Sqrt(i/(float)Mathf.Max(1,count-1));
                    var fish=Instantiate(site.fishPrefab,site.transform);fish.transform.localPosition=new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle*1.5f)*Mathf.Min(site.radius*.15f,1),Mathf.Sin(angle)*radius);fish.transform.localRotation=Quaternion.Euler(0,20+i*9,0);fish.transform.localScale=Vector3.one*Mathf.Max(.01f,site.fishScale);
                    spawnedFish.Add(fish);
                    int fishLayer=LayerMask.NameToLayer("NatureFish");if(fishLayer>=0)foreach(var child in fish.GetComponentsInChildren<Transform>(true))child.gameObject.layer=fishLayer;
                    foreach(var animator in fish.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                    foreach(var animation in fish.GetComponentsInChildren<Animation>(true))animation.enabled=false;
                    foreach(var collider in fish.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                }
            }
            Changed?.Invoke();
        }
        public void Clear(){foreach(var fish in spawnedFish)if(fish){fish.SetActive(false);Destroy(fish);}spawnedFish.Clear();profile=null;EnvironmentManager=null;Sites=Array.Empty<NatureDiscoveryPoint>();Island=null;CurrentProgress=null;root=null;path=null;observing=null;observedTime=0;LastDiscovery=null;Changed?.Invoke();}
        public bool IsDiscovered(string id)=>CurrentProgress!=null&&CurrentProgress.discovered.Contains(id);
        public Vector3 WorldPosition(NatureDiscoveryPoint site)=>site.transform.position;
        void Update()
        {
            if(!Island||!root||CurrentProgress==null||Time.unscaledTime<nextCheck)return;
            const float interval=.2f;nextCheck=Time.unscaledTime+interval;
            var player=IslandWalkPlayer.Active;var camera=Camera.main;
            if(!player||!player.IsSwimming||player.MenuOpen||player.Paused||!camera){observing=null;observedTime=0;return;}
            NatureDiscoveryPoint candidate=null;float best=float.MaxValue;
            foreach(var site in Sites)
            {
                if(IsDiscovered(site.id))continue;var target=site.ClosestPoint(camera.transform.position);var delta=target-camera.transform.position;float distance=delta.magnitude;
                if(distance>site.discoveryDistance||distance>=best)continue;
                if(site.Contains(camera.transform.position))target=site.transform.position;
                var viewport=camera.WorldToViewportPoint(target);if(viewport.z<=0||viewport.x<.15f||viewport.x>.85f||viewport.y<.15f||viewport.y>.85f)continue;
                if(Physics.Linecast(camera.transform.position,target,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                candidate=site;best=distance;
            }
            if(candidate==null){observing=null;observedTime=0;return;}
            if(observing!=candidate.id){observing=candidate.id;observedTime=0;}observedTime+=interval;
            if(observedTime<1.2f)return;
            CurrentProgress.discovered.Add(candidate.id);
            try{Save();LastDiscovery=candidate.displayName;LastDiscoveryUntil=Time.unscaledTime+4;observing=null;observedTime=0;Changed?.Invoke();}
            catch(Exception e){CurrentProgress.discovered.Remove(candidate.id);observing=null;observedTime=0;Debug.LogError("保存自然资源发现记录失败："+e.Message);}
        }
        void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp";
            try{File.WriteAllText(temp,JsonUtility.ToJson(CurrentProgress,true));if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
