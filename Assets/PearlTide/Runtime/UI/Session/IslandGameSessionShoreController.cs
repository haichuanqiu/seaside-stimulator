using UnityEngine;
using UnityEngine.InputSystem;
using PearlTide.Life;
using System;

namespace PearlTide.Presentation
{
    internal sealed class IslandGameSessionShoreController
    {
        readonly IslandGameSession _owner;
        internal IslandGameSessionShoreController(IslandGameSession _owner) => this._owner = _owner;

        MaterialPropertyBlock pigment;
        internal void BindPort()
        {
            pigment=new MaterialPropertyBlock();
            _owner.CultivationFeature.BindTray();
            if (_owner.build)
                _owner.build.BindWorkshop(_owner.Port,_owner.EnterWalk);
            DiningChair.Served+=_owner.HolidayFeature.Dined;
            _owner.Port.title.GetComponent<TitleSaveReset>().Bind(_owner.flow);
            _owner.Port.BindModes(_owner.flow);
            _owner.Port.resume.onClick.AddListener(_owner.ResumeIsland);
            _owner.Port.returnToBeach.onClick.AddListener(_owner.EnterWalk);
            _owner.Port.returnToBeach.GetComponent<WalkSpawnDrag>().Drop=point=>{
                if(_owner.CanReturnToWalk&&_owner.walk.TryEnterAt(point))_owner.RefreshHud();
            };
            _owner.Port.workTickets.onClick.AddListener(_owner.ToggleConstruction);
            _owner.Port.map.onClick.AddListener(_owner.ChooseMapFromTitle);
            _owner.Port.prompt.onClick.AddListener(()=>_owner.HolidayFeature.OpenHoliday(_owner.Office.Tutorial?1:0));
            _owner.Port.minimize.onClick.AddListener(()=>{_owner.tucked=!_owner.tucked;_owner.nextTick=0;});
            _owner.Port.belt[0].onClick.AddListener(()=>_owner.HolidayFeature.OpenHoliday(1));
            _owner.Port.belt[1].onClick.AddListener(()=>_owner.HolidayFeature.OpenHoliday(2));
            _owner.Port.belt[2].onClick.AddListener(_owner.ToggleBook);
            _owner.Port.belt[3].onClick.AddListener(_owner.OpenAtlas);
            _owner.Port.belt[4].onClick.AddListener(_owner.OpenBuild);
            _owner.Port.belt[5].onClick.AddListener(()=>_owner.OpenPresets(false));
            _owner.Port.belt[6].onClick.AddListener(_owner.OpenMap);
            for(int i=0;i<_owner.Port.samples.Length;i++)
            {
                int number=i;
                _owner.Port.samples[i].onClick.AddListener(()=>{_owner.selectedReef=number;DescribeGarden();});
            }
        }
        internal void DescribeGarden()
        {
            var grown=_owner.selectedReef==4 ? _owner.Office.Hybrid:_owner.Office.Grown(IslandGameSession.Ports[_owner.selectedReef]);
            var data=_owner.selectedReef==4 ? null: _owner.Office.At(IslandGameSession.Ports[_owner.selectedReef]);
            bool planted=data?.started==true;
            _owner.Port.growth.fillAmount=grown?1:planted?data.growth/IslandLife.GrowSeconds:0;
            string origin=new[]{"邮戳小岛","蓝湾岛","月牙岛","荧光岛","绯枝 × 碧冠"}[_owner.selectedReef];
            string copy=grown?"建造图册已永久收录，可在每座岛上布置。\n"+(_owner.selectedReef==3?"已学会荧光海，在航线页点亮海岸。":"无需重复照料。挑另一株看看。"):
                _owner.selectedReef==4?"分别养成绯枝和碧冠，就能杂交出潮林。\n亲本会留在原来的海岸。":
                planted?"还需 "+IslandGameSession.Clock(IslandLife.GrowSeconds-data.growth)+"   ·   已清理 "+(data.brushed?3:data.VisitsToReef)+" / 3 片藻膜\n"+(data.brushed?"去别的岛时也会生长。":"在原生礁点按住 R 刷藻，可提早长成。"):
                "游到"+origin+"的标记处，按住 R 采集。\n种苗会留在浅滩，任它自然长大也可以。";
            _owner.holiday.Show(IslandGameSession.ReefNames[_owner.selectedReef],copy,"图鉴   "+_owner.Office.Stamps+" / 10    ·    绯枝与碧冠可以杂交",5+Math.Min(_owner.selectedReef,3),origin,grown?"去布置":"返回海岸","打开育种架");
            _owner.Port.wish.gameObject.SetActive(false);_owner.holiday.art.gameObject.SetActive(true);
            _owner.holiday.art.sprite=_owner.Port.specimens[_owner.selectedReef].sprite;
            for(int i=0;i<4;i++)
            {
                _owner.Port.samples[i].image.color=i==_owner.selectedReef?new Color32(255,207,106,255):new Color32(230,222,192,255);
                bool found=i==4?_owner.Office.Hybrid:_owner.Office.At(IslandGameSession.Ports[i])?.started==true;
                _owner.Port.specimens[i].color=found?Color.white:new Color(.23f,.34f,.3f,.45f);
            }
        }
        internal void ClearGarden()
        {
            if(_owner.nursery)IslandGameSession.Destroy(_owner.nursery);
            _owner.nursery=null;
            if(_owner.holiday && _owner.Port){_owner.Port.field.SetActive(false);_owner.Port.bubble.SetActive(false);}
        }
        internal bool SeaBed(Vector3 from,out Vector3 location)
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
            var marker=_owner.port switch
            {
                "postmark"=>new Vector3(2,-2.53f,0),
                "blue-bay"=>new Vector3(3,-2.41f,-10),
                "crescent"=>new Vector3(-150,-2.34f,-59),
                "firefly-cove"=>new Vector3(-20,-1.76f,43),
                _=>_owner.host.transform.position+_owner.host.IslandFacing*16
            };
            _owner.reef=SeaBed(marker,out var bed)?bed:marker;
            PlotGarden();
        }
        internal void PlotGarden()
        {
            if(!_owner.host)return;
            if(_owner.nursery)IslandGameSession.Destroy(_owner.nursery);
            _owner.nursery=new GameObject("Coastal nursery");
            _owner.nursery.transform.position=_owner.reef;
            for(int i=0;i<4;i++)
            {
                var tpl=_owner.holiday.reefs[i==3?4:_owner.Species];
                var root=IslandGameSession.Instantiate(tpl,_owner.nursery.transform,false);
                root.GetComponent<Collider>().enabled=false;
                var t=_owner.corals[i]=root.transform;
                var delta=new[]{new Vector3(-.75f,0,.25f),new Vector3(.7f,0,.5f),new Vector3(.35f,0,-.73f),new Vector3(-1.1f,0,-1.3f)}[i];
                t.position=SeaBed(_owner.reef+delta,out var point)?point:_owner.reef+delta;
                t.localRotation=Quaternion.Euler(0,i*136,0);
                if(i==3)root.SetActive(_owner.Office.Hybrid);
                else _owner.bloom[i]=root.GetComponentInChildren<Renderer>();
            }
            _owner.CultivationFeature.PlantRackModels();
            ShowGrowth(_owner.Office.At(_owner.port));
        }
        void ShowGrowth(Shore s)
        {
            if(!_owner.nursery)return;
            _owner.CultivationFeature.GrowRack();
            for(int i=0;i<3;i++)
            {
                float level=s.started?Mathf.Clamp01(s.growth/IslandLife.GrowSeconds):0;
                float scale=i==0?1f+.25f*level:Mathf.Lerp(.22f,1.1f,level);
                _owner.corals[i].localScale=Vector3.one*scale;
                var mat=_owner.bloom[i].sharedMaterial;
                bool clear=!s.started||s.brushed||s.mature||i<s.VisitsToReef;
                float cover=clear?0:(s.VisitsToReef==i?.82f*(1-s.brush/1.25f):.82f);
                var color=Color.Lerp(mat.color,new Color(.29f,.43f,.12f),cover);
                pigment.SetColor("_BaseColor",color);
                pigment.SetColor("_EmissionColor",color*(clear?.28f:.05f));
                _owner.bloom[i].SetPropertyBlock(pigment);
            }
        }
        float gather;
        internal void TendShore(Keyboard kb)
        {
            if(!_owner.nursery){if(Time.frameCount<=_owner.gardenWait)return;FindGarden();gather=0;}
            var s=_owner.Office.At(_owner.port);
            if(_owner.host.IsSwimming&&!_owner.host.IsInSea)_owner.HolidayFeature.Witness(Experience.Bathe);
            if(s.started&&s.request==0&&!s.satisfied&&_owner.host.IsInSea&&Vector3.Distance(_owner.host.transform.position,_owner.reef)<4.6f)
                _owner.HolidayFeature.Witness(Experience.Swim);
            if(s.mature||s.brushed){_owner.CultivationFeature.TendRack(kb);return;}
            var dist=Vector3.Distance(_owner.host.transform.position,_owner.reef);
            bool holding=dist<4.6f && _owner.host.IsInSea && kb?.rKey.isPressed==true;
            if(!holding){gather=0;return;}
            if(!s.started)
            {
                gather+=Mathf.Min(.1f,Time.deltaTime);
                if(gather<.8f)return;
                if(_owner.Office.BeginDive(_owner.port))
                {
                    gather=0;
                    _owner.Notify("留下两株幼苗  ·  按住 R 继续清理藻膜  ·  +150 贝币","发现"+IslandGameSession.ReefNames[_owner.Species]);
                    _owner.HolidayFeature.Witness(Experience.Swim);
                }
            }
            else if(_owner.Office.Tend(_owner.port,Time.deltaTime))
                _owner.Notify(s.brushed?"可以离开啦，成熟后永久收录":"还剩 "+(3-s.VisitsToReef)+" 片，继续按住 R","清掉一片藻膜  ·  生长提前 30 秒");
            ShowGrowth(s);
            _owner.nextTick=0;
        }
        void ShowGreeting(Shore data)
        {
            var visitor=_owner.walk.GuestInReach(_owner.host.transform.position);
            if(!visitor)return;
            var head=visitor.transform.position+Vector3.up*2.2f;
            var pos=_owner.walk.sceneCamera.WorldToViewportPoint(head);
            if(pos.z<0||pos.x<.1f||pos.x>.9f||pos.y<.13f||pos.y>.8f)return;
            _owner.Port.bubble.SetActive(true);
            _owner.Port.Locate(_owner.walk.sceneCamera,head);
            PortView.Paint(_owner.Port.stamp,13);
            _owner.Port.bubbleLabel.text=data.satisfied?"Y  收下谢礼":"Y  问问客人";
            _owner.Port.progress.fillAmount=0;
        }
        internal void PresentBeach()
        {
            if(!_owner.holiday||!_owner.Port)return;
            bool show=_owner.ready&&_owner.port!=null&&_owner.GameplayVisible&&!_owner.launching&&!_owner.Editing&&!(_owner.walk.Backpack &&_owner.walk.Backpack.Open)&&(_owner.Walking?_owner.host&&!_owner.host.MenuOpen:_owner.CanReturnToWalk);
            if(_owner.construction && _owner.construction.panel.activeInHierarchy)show=false;
            _owner.Port.field.SetActive(show && _owner.resort==null);
            _owner.Port.returnToBeach.gameObject.SetActive(show&&!_owner.Walking);
            _owner.Port.workTickets.gameObject.SetActive(show&&!_owner.Walking);
            if(!show)return;
            var data=_owner.Office.At(_owner.port);
            bool see=_owner.Walking&&_owner.nursery&&_owner.tracking&&((!data.mature&&!data.brushed)||(data.request==0&&!data.satisfied));
            _owner.Port.bubble.SetActive(see);
            if(see)
            {
                var d=Vector3.Distance(_owner.host.transform.position,_owner.reef);
                _owner.Port.Locate(_owner.walk.sceneCamera,_owner.reef+Vector3.up*1.95f);
                bool near=d<4.6f&&_owner.host.IsInSea;
                var towards=_owner.host.transform.InverseTransformPoint(_owner.reef);
                string arrow=towards.z<0?"转身  ":Mathf.Abs(towards.x)>towards.z*.55f?(towards.x>0?"右侧  ":"左侧  "):"";
                _owner.Port.bubbleLabel.text=near?(data.started?$"按住 R  刷藻 {data.VisitsToReef}/3":"按住 R  采苗"):arrow+"浅滩  "+Mathf.CeilToInt(d)+" m";
                _owner.Port.progress.fillAmount=data.started?data.brush/1.25f:gather/.8f;
                PortView.Paint(_owner.Port.stamp,data.started?15:2);
            }
            if(!see&&_owner.Walking&&_owner.nursery)_owner.CultivationFeature.ShowRackMarker();
            if(_owner.Walking&&_owner.host.CanSpeak)ShowGreeting(data);
            if(Time.unscaledTime<_owner.nextTick)return;
            _owner.nextTick=Time.unscaledTime+.22f;
            ShowGrowth(data);
            _owner.Port.place.text=_owner.flow.islandController.CurrentIsland.displayName+"   ·   第 "+(data.visits+1)+" 班";
            _owner.Port.funds.text=_owner.Office.Wallet.ToString("N0")+" 贝币    "+IslandGameSession.Clock(IslandLife.StaySeconds-data.stay);
            _owner.Port.clock.fillAmount=data.stay/IslandLife.StaySeconds;
            _owner.Port.task.SetActive(!_owner.tucked);
            _owner.Port.minimize.GetComponentInChildren<UnityEngine.UI.Text>().text=_owner.tucked?"+":"－";
            PortView.Paint(_owner.Port.sticker,data.satisfied?13:new[]{2,3,14,6,5}[data.request]);
            _owner.Port.taskName.text=!_owner.Walking?"俯瞰小岛":data.satisfied?"来信附有谢礼":!_owner.Office.Tutorial?"第一天到海边":data.request==0?"浅海采苗":IslandGameSession.Wishes[data.request];
            _owner.Port.taskHint.text=!_owner.Walking?"点漫游回到沙滩。也可以把漫游图标拖到想去的位置。":data.satisfied?
               "H 收下谢礼，读下一封来信。\n随时可以换个心愿。":
               new[]{"WASD 游向浅滩，在标记处\n按住 R 采苗，再刷去藻膜。","H 领取晚餐蓝图，放好桌椅。\n保存后靠近椅子，按 F 入座。","按 I 选一页手记，拍照后发表。","按 B 布置滑梯，回去滑一次。","H 挑选泳池，改成浅塘。\n回到岛上，在池中游一圈。"}[data.request];
            if(_owner.Walking && !data.satisfied && data.started && data.request==0)
                _owner.Port.taskHint.text="游到标记处，看看上次种的珊瑚。";
            _owner.Port.nextHint.text=_owner.Walking?"按住 Alt 点击图标    ·    H 读信":"N 群岛航线    ·    M 本岛地图";
        }
    }
}
