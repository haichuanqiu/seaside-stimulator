using UnityEngine;
using UnityEngine.InputSystem;
using PearlTide.Life;
using System;

namespace PearlTide.Presentation
{
    public sealed partial class IslandGameSession
    {
        bool tucked, tracking;
        GameObject nursery;
        int selectedReef;
        Vector3 reef;
        readonly Transform[] corals=new Transform[4];
        readonly Renderer[] bloom=new Renderer[3];
        MaterialPropertyBlock pigment;
        PortView Port=>holiday.port;
        void BindPort()
        {
            pigment=new MaterialPropertyBlock();
            BindTray();
            build.BindWorkshop(Port,EnterWalk);
            DiningChair.Served+=Dined;
            Port.resume.onClick.AddListener(ResumeIsland);
            Port.returnToBeach.onClick.AddListener(EnterWalk);
            Port.returnToBeach.GetComponent<WalkSpawnDrag>().Drop=point=>{
                if(CanReturnToWalk&&walk.TryEnterAt(point))RefreshHud();
            };
            Port.workTickets.onClick.AddListener(ToggleConstruction);
            Port.map.onClick.AddListener(ChooseMapFromTitle);
            Port.prompt.onClick.AddListener(()=>OpenHoliday(Office.Tutorial?1:0));
            Port.minimize.onClick.AddListener(()=>{tucked=!tucked;nextTick=0;});
            Port.belt[0].onClick.AddListener(()=>OpenHoliday(1));
            Port.belt[1].onClick.AddListener(()=>OpenHoliday(2));
            Port.belt[2].onClick.AddListener(ToggleBook);
            Port.belt[3].onClick.AddListener(OpenAtlas);
            Port.belt[4].onClick.AddListener(OpenBuild);
            Port.belt[5].onClick.AddListener(()=>OpenPresets(false));
            Port.belt[6].onClick.AddListener(OpenMap);
            for(int i=0;i<Port.samples.Length;i++)
            {
                int number=i;
                Port.samples[i].onClick.AddListener(()=>{selectedReef=number;DescribeGarden();});
            }
        }
        void DescribeGarden()
        {
            var grown=selectedReef==4 ? Office.Hybrid:Office.Grown(Ports[selectedReef]);
            var data=selectedReef==4 ? null: Office.At(Ports[selectedReef]);
            bool planted=data?.started==true;
            Port.growth.fillAmount=grown?1:planted?data.growth/IslandLife.GrowSeconds:0;
            string origin=new[]{"邮戳小岛","蓝湾岛","月牙岛","荧光岛","绯枝 × 碧冠"}[selectedReef];
            string copy=grown?"建造图册已永久收录，可在每座岛上布置。\n"+(selectedReef==3?"已学会荧光海，在航线页点亮海岸。":"无需重复照料。挑另一株看看。"):
                selectedReef==4?"分别养成绯枝和碧冠，就能杂交出潮林。\n亲本会留在原来的海岸。":
                planted?"还需 "+Clock(IslandLife.GrowSeconds-data.growth)+"   ·   已清理 "+(data.brushed?3:data.VisitsToReef)+" / 3 片藻膜\n"+(data.brushed?"去别的岛时也会生长。":"在原生礁点按住 R 刷藻，可提早长成。"):
                "游到"+origin+"的标记处，按住 R 采集。\n种苗会留在浅滩，任它自然长大也可以。";
            holiday.Show(ReefNames[selectedReef],copy,"图鉴   "+Office.Stamps+" / 10    ·    绯枝与碧冠可以杂交",5+Math.Min(selectedReef,3),origin,grown?"去布置":"返回海岸","打开育种架");
            Port.wish.gameObject.SetActive(false);holiday.art.gameObject.SetActive(true);
            holiday.art.sprite=Port.specimens[selectedReef].sprite;
            for(int i=0;i<4;i++)
            {
                Port.samples[i].image.color=i==selectedReef?new Color32(255,207,106,255):new Color32(230,222,192,255);
                bool found=i==4?Office.Hybrid:Office.At(Ports[i])?.started==true;
                Port.specimens[i].color=found?Color.white:new Color(.23f,.34f,.3f,.45f);
            }
        }
        void ClearGarden()
        {
            if(nursery)Destroy(nursery);
            nursery=null;
            if(holiday && Port){Port.field.SetActive(false);Port.bubble.SetActive(false);}
        }
        bool SeaBed(Vector3 from,out Vector3 location)
        {
            float y=WalkWater.MeanSeaLevel;
            var hits=Physics.RaycastAll(new Vector3(from.x,y+8,from.z),Vector3.down,22,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float best=-100;
            foreach(var hit in hits)
            {
                if(hit.normal.y<.42f || Mathf.Abs(hit.point.y-y)<.02f)continue;
                best=Mathf.Max(best,hit.point.y);
            }
            location=new Vector3(from.x,best,from.z);
            return best<y-1.38f && best>y-4.5f;
        }
        void FindGarden()
        {
            // Stable habitat coordinates. Neither the camera nor the player's last bed can move a nursery.
            var marker=port switch
            {
                "postmark"=>new Vector3(2,-2.53f,0),
                "blue-bay"=>new Vector3(3,-2.41f,-10),
                "crescent"=>new Vector3(-150,-2.34f,-59),
                "firefly-cove"=>new Vector3(-20,-1.76f,43),
                _=>host.transform.position+host.IslandFacing*16
            };
            reef=SeaBed(marker,out var bed)?bed:marker;
            PlotGarden();
        }
        void PlotGarden()
        {
            if(!host)return;
            if(nursery)Destroy(nursery);
            nursery=new GameObject("Coastal nursery");
            nursery.transform.position=reef;
            for(int i=0;i<4;i++)
            {
                var tpl=holiday.reefs[i==3?4:Species];
                var root=Instantiate(tpl,nursery.transform,false);
                root.GetComponent<Collider>().enabled=false;
                var t=corals[i]=root.transform;
                var delta=new[]{new Vector3(-.75f,0,.25f),new Vector3(.7f,0,.5f),new Vector3(.35f,0,-.73f),new Vector3(-1.1f,0,-1.3f)}[i];
                t.position=SeaBed(reef+delta,out var point)?point:reef+delta;
                t.localRotation=Quaternion.Euler(0,i*136,0);
                if(i==3)root.SetActive(Office.Hybrid);
                else bloom[i]=root.GetComponentInChildren<Renderer>();
            }
            PlantRackModels();
            ShowGrowth(Office.At(port));
        }
        void ShowGrowth(Shore s)
        {
            if(!nursery)return;
            GrowRack();
            for(int i=0;i<3;i++)
            {
                float level=s.started?Mathf.Clamp01(s.growth/IslandLife.GrowSeconds):0;
                float scale=i==0?1f+.25f*level:Mathf.Lerp(.22f,1.1f,level);
                corals[i].localScale=Vector3.one*scale;
                var mat=bloom[i].sharedMaterial;
                bool clear=!s.started||s.brushed||s.mature||i<s.VisitsToReef;
                float cover=clear?0:(s.VisitsToReef==i?.82f*(1-s.brush/1.25f):.82f);
                var color=Color.Lerp(mat.color,new Color(.29f,.43f,.12f),cover);
                pigment.SetColor("_BaseColor",color);
                pigment.SetColor("_EmissionColor",color*(clear?.28f:.05f));
                bloom[i].SetPropertyBlock(pigment);
            }
        }
        float gather;
        void TendShore(Keyboard kb)
        {
            if(!nursery){if(Time.frameCount<=gardenWait)return;FindGarden();gather=0;}
            var s=Office.At(port);
            if(host.IsSwimming&&!host.IsInSea)Witness(Experience.Bathe);
            if(s.started&&s.request==0&&!s.satisfied&&host.IsInSea&&Vector3.Distance(host.transform.position,reef)<4.6f)
                Witness(Experience.Swim);
            if(s.mature||s.brushed){TendRack(kb);return;}
            var dist=Vector3.Distance(host.transform.position,reef);
            bool holding=dist<4.6f && host.IsInSea && kb?.rKey.isPressed==true;
            if(!holding){gather=0;return;}
            if(!s.started)
            {
                gather+=Mathf.Min(.1f,Time.deltaTime);
                if(gather<.8f)return;
                if(Office.BeginDive(port))
                {
                    gather=0;
                    Notify("留下两株幼苗  ·  按住 R 继续清理藻膜  ·  +150 贝币","发现"+ReefNames[Species]);
                    Witness(Experience.Swim);
                }
            }
            else if(Office.Tend(port,Time.deltaTime))
                Notify(s.brushed?"可以离开啦，成熟后永久收录":"还剩 "+(3-s.VisitsToReef)+" 片，继续按住 R","清掉一片藻膜  ·  生长提前 30 秒");
            ShowGrowth(s);
            nextTick=0;
        }
        void ShowGreeting(Shore data)
        {
            var visitor=walk.GuestInReach(host.transform.position);
            if(!visitor)return;
            var head=visitor.transform.position+Vector3.up*2.2f;
            var pos=build.sceneCamera.WorldToViewportPoint(head);
            if(pos.z<0||pos.x<.1f||pos.x>.9f||pos.y<.13f||pos.y>.8f)return;
            Port.bubble.SetActive(true);
            Port.Locate(build.sceneCamera,head);
            PortView.Paint(Port.stamp,13);
            Port.bubbleLabel.text=data.satisfied?"Y  收下谢礼":"Y  问问客人";
            Port.progress.fillAmount=0;
        }
        void PresentBeach()
        {
            if(!holiday||!Port)return;
            bool show=ready&&port!=null&&GameplayVisible&&!launching&&!build.IsEditing&&!(walk.Backpack &&walk.Backpack.Open)&&(Walking?host&&!host.MenuOpen:CanReturnToWalk);
            if(construction && construction.panel.activeInHierarchy)show=false;
            Port.field.SetActive(show && resort==null);
            Port.returnToBeach.gameObject.SetActive(show&&!Walking);
            Port.workTickets.gameObject.SetActive(show&&!Walking);
            if(!show)return;
            var data=Office.At(port);
            bool see=Walking&&nursery&&tracking&&((!data.mature&&!data.brushed)||(data.request==0&&!data.satisfied));
            Port.bubble.SetActive(see);
            if(see)
            {
                var d=Vector3.Distance(host.transform.position,reef);
                Port.Locate(build.sceneCamera,reef+Vector3.up*1.95f);
                bool near=d<4.6f&&host.IsInSea;
                var towards=host.transform.InverseTransformPoint(reef);
                string arrow=towards.z<0?"转身  ":Mathf.Abs(towards.x)>towards.z*.55f?(towards.x>0?"右侧  ":"左侧  "):"";
                Port.bubbleLabel.text=near?(data.started?$"按住 R  刷藻 {data.VisitsToReef}/3":"按住 R  采苗"):arrow+"浅滩  "+Mathf.CeilToInt(d)+" m";
                Port.progress.fillAmount=data.started?data.brush/1.25f:gather/.8f;
                PortView.Paint(Port.stamp,data.started?15:2);
            }
            if(!see&&Walking&&nursery)ShowRackMarker();
            if(Walking&&host.CanSpeak)ShowGreeting(data);
            if(Time.unscaledTime<nextTick)return;
            nextTick=Time.unscaledTime+.22f;
            ShowGrowth(data);
            Port.place.text=flow.islandController.CurrentIsland.displayName+"   ·   第 "+(data.visits+1)+" 班";
            Port.funds.text=Office.Wallet.ToString("N0")+" 贝币    "+Clock(IslandLife.StaySeconds-data.stay);
            Port.clock.fillAmount=data.stay/IslandLife.StaySeconds;
            Port.task.SetActive(!tucked);
            Port.minimize.GetComponentInChildren<UnityEngine.UI.Text>().text=tucked?"+":"－";
            PortView.Paint(Port.sticker,data.satisfied?13:new[]{2,3,14,6,5}[data.request]);
            Port.taskName.text=!Walking?"俯瞰小岛":data.satisfied?"来信附有谢礼":!Office.Tutorial?"第一天到海边":data.request==0?"浅海采苗":Wishes[data.request];
            Port.taskHint.text=!Walking?"点漫游回到沙滩。也可以把漫游图标拖到想去的位置。":data.satisfied?
               "H 收下谢礼，读下一封来信。\n随时可以换个心愿。":
               new[]{"WASD 游向浅滩，在标记处\n按住 R 采苗，再刷去藻膜。","H 领取晚餐蓝图，放好桌椅。\n保存后靠近椅子，按 F 入座。","按 I 选一页手记，拍照后发表。","按 B 布置滑梯，回去滑一次。","H 挑选泳池，改成浅塘。\n回到岛上，在池中游一圈。"}[data.request];
            if(Walking && !data.satisfied && data.started && data.request==0)
                Port.taskHint.text="游到标记处，看看上次种的珊瑚。";
            Port.nextHint.text=Walking?"按住 Alt 点击图标    ·    H 读信":"N 群岛航线    ·    M 本岛地图";
        }
    }
}
