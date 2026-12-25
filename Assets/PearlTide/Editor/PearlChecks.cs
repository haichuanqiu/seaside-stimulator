using System;
using System.IO;
using System.Linq;
using PearlTide.Life;
using PearlTide.Presentation;
using PearlTide.Model.Buildings;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PearlTide.Editor
{
    public static class PearlChecks
    {
        const string Root="Assets/PearlTide";
        static void Check(bool ok, string what)
        {
            if(!ok)throw new InvalidOperationException("Pearl Tide  ·  "+what);
        }

        [MenuItem("Tools/Pearl Tide/Verify island and save boundaries")]
        static void VerifyMenu() => Debug.Log(Verify());

        // Does not switch scenes, enter play, select a save slot or touch the player's files.
        public static string Verify()
        {
            Check(!EditorApplication.isPlaying && SceneManager.GetActiveScene().path==Root+"/Scenes/PearlTide_Arrival.unity",
                "请在编辑模式打开 PearlTide_Arrival。");
            var assets=AssetDatabase.FindAssets("",new[]{Root}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>!AssetDatabase.IsValidFolder(p)).Distinct().ToArray();
            var foreign=AssetDatabase.GetDependencies(assets,true)
                .Where(p=>p.StartsWith("Assets/CoralBayNext/") || p.StartsWith("Assets/Tidelight/") || p.StartsWith("Assets/scenePreview/")).ToArray();
            Check(foreign.Length==0,"跨目录依赖 "+string.Join(", ",foreign));
            var invalid=typeof(IslandLife).Assembly.GetReferencedAssemblies().Select(a=>a.Name)
                .Where(n=>n.StartsWith("Pearl") || n.StartsWith("CoralBay") || n.StartsWith("Tidelight")).ToArray();
            Check(invalid.Length==0,"生活程序集依赖 "+string.Join(",",invalid));
            var root=SceneManager.GetActiveScene().GetRootGameObjects();
            var missing=root.SelectMany(x=>x.GetComponentsInChildren<Transform>(true))
                .Where(x=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(x.gameObject)>0).Select(x=>x.name).ToArray();
            Check(missing.Length==0,"场景脚本缺失 "+string.Join(",",missing));
            var hud=UnityEngine.Object.FindFirstObjectByType<HolidayView>(FindObjectsInactive.Include);
            Check(hud && hud.grid && hud.notice && hud.book && hud.tide && hud.strand &&
                hud.tabs.Length==4 && hud.tabs.All(t=>t) && hud.illustrations.All(s=>s),"旅行手册引用不完整");
            var editor=UnityEngine.Object.FindFirstObjectByType<IslandBuildingEditor>(FindObjectsInactive.Include);
            Check(editor,"缺少建造入口");
            var port=hud.port;
            Check(port&&port.resume&&port.map&&port.tray&&port.workshop&&port.subjects&&port.commit&&
                port.plugs.Length==8&&port.parents.Length==4&&port.outputs.Length==6&&port.actions.Length==8&&
                port.outputs.All(image=>image&&image.sprite)&&hud.reefs.Length==10&&hud.reefs.All(t=>t&&t.GetComponentInChildren<MeshRenderer>()),
                "岛上手册、育种架或改造栏不完整");
            var store=new BuildingStore("",key=>editor.WorldData.DefinitionExists(key));
            var catalog=AssetDatabase.LoadAssetAtPath<ArrivalIslandCatalog>(Root+"/Data/ArrivalIslands/IslandCatalog.asset");
            Check(catalog.startingIsland.islandId==IslandLife.FirstIsland,"首岛应为月牙岛");
            foreach(var id in new[]{"postmark","blue-bay","crescent","firefly-cove"})
            {
                var island=AssetDatabase.LoadAssetAtPath<ArrivalIslandDefinition>(Root+"/Data/ArrivalIslands/"+id+".asset");
                Check(island && island.environmentPrefab && island.layoutSave && (id==IslandLife.FirstIsland ? island.purchasePrice==0 : island.purchasePrice>0),id);
                var document=store.Decode(island.layoutSave.text);
                if(id==IslandLife.FirstIsland)
                {
                    Check(!document.nodes.Any(),"首岛必须从空建筑布局开始");
                    Check(island.walkArrivalPoint==new Vector3(-158,0,-29),"月牙岛起点改变");
                    var grove=island.environmentPrefab.transform.Find("Shore grove");
                    Check(grove && grove.Cast<Transform>().Count(t=>t.name=="crescent-palm")==12,"月牙岛初始椰林密度");
                }
                if(id=="blue-bay")Check(document.nodes.OfType<HouseBlockNode>().Where(b=>b.floorIndex==0)
                    .Select(b=>b.transform.yaw).Distinct().Count()>=2,"蓝湾副屋朝向丢失");
            }
            for(int i=0;i<10;i++)Check(editor.WorldData.DefinitionExists("tide-"+i),"珊瑚 "+i);
            var shore=Resources.Load<GameObject>("PearlResort/ShoreSession");
            Check(shore && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(shore)==0 &&
                shore.GetComponent<IShoreLife>()!=null && shore.GetComponent<IShorePlan>()!=null,
                "缺少岛屿经营与预设摆放接口");
            var ui=shore.GetComponent<UnityEngine.UIElements.UIDocument>();
            Check(ui && ui.visualTreeAsset && ui.panelSettings,"生活界面资源缺失");
            var tree=ui.visualTreeAsset.CloneTree();
            foreach(var key in new[]{"acceptOpening","pierBuild","lobbyBuild","roomBuild","confirmOpening","upgradeIsland","build","ferryMap"})
                Check(UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Button>(tree,key,(string)null)!=null,"生活入口缺失 "+key);
            CheckPassport();
            return "Pearl Tide  ·  "+assets.Length+" 项资产，4 岛布局、10 种珊瑚、依赖隔离和护照重读通过。";
        }

        static void CheckPassport()
        {
            var dir=Path.GetFullPath(Path.Combine("Temp","PearlTideChecks",Guid.NewGuid().ToString("N")));
            var fresh=new IslandLife(dir,750);
            Check(fresh.Owns("crescent") && !fresh.Owns("postmark") && fresh.ArriveAtHome,"新护照应只从月牙岛出发");
            var legacy=new Passport{coins=750};
            legacy.shores.Add(new Shore{id="postmark"});
            File.WriteAllText(Path.Combine(dir,"passport.json"),JsonUtility.ToJson(legacy));
            var office=new IslandLife(dir,0);
            Check(office.ArriveAtHome && office.Owns("crescent") && office.Owns("postmark") && office.Wallet==750,"保留原岛并迁移首岛");
            Check(!new IslandLife(dir,0).ArriveAtHome,"不能反复覆盖最后一次停留");
            const string home="postmark", bay="blue-bay", firefly="firefly-cove";
            Check(office.Owns(home) && !office.Buy(bay,1200) && !office.CanCross,"初始航线");
            office.Advance(home,500,false);
            Check(office.Wallet==750 && office.At(home).visits==0,"未接待住客却获得收入");
            office.Begin();
            Check(office.BeginDive(home) && !office.BeginDive(home),"下海重复发奖");
            Check(!office.Witness(home,Experience.Dinner)&&!office.DinnerPlan,"第一封来信不应被晚餐完成");
            Check(office.Witness(home,Experience.Swim),"采苗心愿");
            office.Redeem(home);
            office.Redeem(home);
            Check(office.DinnerPlan&&!office.Witness(home,Experience.Ride),"晚餐和滑梯心愿混淆");
            Check(office.Wallet==1250 && office.Buy(bay,1200) && !office.Buy(bay,1200),"购岛重复扣费或谢礼重复发放");
            office.BeginDive(bay);
            for(int i=0;i<60;i++)office.Tend(home,.1f);
            Check(!office.Grown(home) && !office.CanCross,"除藻重复生效");
            office.Advance(bay,91);
            Check(office.Grown(home) && !office.Grown(bay),"跨岛生长");
            office.Advance(home,90);
            Check(office.CanCross,"杂交条件");
            Check(office.Plant(bay,0,1,4)&&!office.Plant(bay,1,0,4)&&!office.Plant(bay,2,3,1),"苗架和亲本校验");
            Check(!office.Harvest(4),"未成熟不能采收");
            office.Advance(bay,76);
            Check(office.Harvest(4),"杂交收获");
            var value=office.Wallet;
            Check(!office.Harvest(4),"重复收取");
            Check(office.Wallet==value && office.Hybrid,"杂交重复发奖");
            Check(office.Survey(home,new[]{"reef"})==120 && office.Survey(home,new[]{"reef"})==0,"观察记录重复发奖");
            Check(office.Buy(firefly,10) && office.BeginDive(firefly),"测试岛");
            office.Advance(firefly,240);
            office.ToggleGlow(bay);
            var restored=new IslandLife(dir,0);
            Check(restored.Wallet==office.Wallet && restored.Tutorial && restored.Stamps==4 && restored.Lit(bay) &&
                restored.At(firefly).visits==1 && restored.At(home).request==1,"护照重读");
            var recipes=new System.Collections.Generic.HashSet<int>();
            for(int a=0;a<4;a++)for(int b=a+1;b<4;b++)
            {
                int pair=IslandLife.Pair(a,b);
                Check(pair>=4&&pair<10&&pair==IslandLife.Pair(b,a)&&recipes.Add(pair),"亲本映射");
            }
            Check(recipes.Count==6&&IslandLife.Pair(2,2)<0,"不同配方数量");
            Check(restored.Plant(home,1,0,7),"复育");
            for(int tick=0;tick<20;tick++)restored.Polish(home,7,.1f);
            restored.Advance(bay,36);
            var afterTravel=new IslandLife(dir,0);
            afterTravel.Advance(home,36);
            long before=afterTravel.Wallet;
            Check(afterTravel.Harvest(7)&&afterTravel.Wallet==before,"二次收获不重复发钱");
            Check(Directory.GetFiles(dir).All(p=>Path.GetFileName(p).StartsWith("passport.json")),"生活存档越界");
        }
    }
}
