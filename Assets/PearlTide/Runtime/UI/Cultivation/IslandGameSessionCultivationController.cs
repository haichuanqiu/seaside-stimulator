using UnityEngine;
using UnityEngine.InputSystem;
using PearlTide.Life;

namespace PearlTide.Presentation
{
    internal sealed class IslandGameSessionCultivationController
    {
        readonly IslandGameSession _owner;
        internal IslandGameSessionCultivationController(IslandGameSession _owner) => this._owner = _owner;

        internal void PlantInBuild(int i)
        {
            if(!_owner.HolidayFeature.Unlocked("tide-"+i))return;
            _owner.HolidayFeature.CloseHoliday();
            _owner.OpenBuild();
            if(_owner.Editing)_owner.build.BeginPlacement("tide-"+i);
        }
        internal void BindTray()
        {
            _owner.Port.backToBook.onClick.AddListener(()=>_owner.HolidayFeature.OpenHoliday(2));
            _owner.Port.useCoral.onClick.AddListener(()=>PlantInBuild(_owner.result));
            for(int i=0;i<4;i++)
            {
                int k=i;
                _owner.Port.parents[i].onClick.AddListener(()=>{
                    if(!_owner.Office.Grown(IslandGameSession.Ports[k])){_owner.Port.instructions.text="要先养成"+IslandGameSession.ReefNames[k]+"。\n到它的原生岛采苗。";return;}
                    if(_owner.mother<0||_owner.father>=0){_owner.mother=k;_owner.father=-1;}
                    else if(k==_owner.mother)_owner.mother=-1;else _owner.father=k;
                    _owner.result=IslandLife.Pair(_owner.mother,_owner.father);
                    PaintTray();
                });
            }
            for(int i=0;i<8;i++){int k=i;_owner.Port.plugs[i].onClick.AddListener(()=>TendCell(k));}
            for(int i=0;i<6;i++)
            {
                int k=i+4;
                _owner.Port.offspring[i].onClick.AddListener(()=>{
                    for(int x=0;x<4;x++)for(int y=x+1;y<4;y++)
                        if(IslandLife.Pair(x,y)==k){_owner.mother=x;_owner.father=y;}
                    _owner.result=k;PaintTray();
                });
            }
        }
        internal void OpenTray()
        {
            _owner.mother=_owner.father=_owner.result=-1;
            _owner.Port.tray.SetActive(true);_owner.Port.journal.SetActive(false);PaintTray();
        }
        void PaintTray()
        {
            var cream=new Color32(249,232,200,255);
            var ripe=new Color32(255,203,99,255);
            var muted=new Color32(167,188,172,255);
            var sea=new Color32(187,226,217,255);
            for(int i=0;i<4;i++)_owner.Port.parents[i].image.color=_owner.mother==i||_owner.father==i?ripe:_owner.Office.Grown(IslandGameSession.Ports[i])?cream:muted;
            for(int i=0;i<8;i++)
            {
                var c=_owner.Office.Cell(i);
                bool ready=c!=null&&c.age>=IslandLife.Incubation;
                _owner.Port.plugs[i].image.color=ready?ripe:c==null?sea:cream;
                _owner.Port.strains[i].enabled=c!=null;
                if(c!=null)_owner.Port.strains[i].sprite=_owner.Port.outputs[c.product-4].sprite;
                _owner.Port.cells[i].text=c==null?"空位 "+(i+1):ready?"收取":IslandGameSession.Clock(IslandLife.Incubation-c.age);
            }
            for(int i=0;i<6;i++)
            {
                _owner.Port.outputs[i].color=_owner.Office.Known(i+4)?Color.white:new Color(.19f,.35f,.3f,.45f);
                _owner.Port.offspring[i].image.color=_owner.result==i+4?ripe:cream;
            }
            bool own=_owner.result>=4 && _owner.Office.Known(_owner.result);
            _owner.Port.useCoral.gameObject.SetActive(own);
            _owner.Port.recipe.text=own?IslandGameSession.ReefNames[_owner.result]:_owner.mother<0?"今天想种什么？":
                IslandGameSession.ReefNames[_owner.mother].Replace("珊瑚","")+"  ×  "+(_owner.father<0?"？":IslandGameSession.ReefNames[_owner.father].Replace("珊瑚",""));
            _owner.Port.instructions.text=own?"新品种已永久收录。\n可在任意岛屿反复布置。":
                _owner.result<4?"亲本在原生岛长成后就能扦插。\n点下方剪影查看搭配。":
                !_owner.Office.Grown(IslandGameSession.Ports[_owner.mother])||!_owner.Office.Grown(IslandGameSession.Ports[_owner.father])?"先养成这两种珊瑚。\n回图鉴可以查它们的原生岛。":
                "点一个空位，亲本会保留。\n在海中除藻能让它提早成熟。";
        }
        void TendCell(int cell)
        {
            var c=_owner.Office.Cell(cell);
            if(c!=null)
            {
                _owner.mother=c.left;_owner.father=c.right;_owner.result=c.product;
                bool first=!_owner.Office.Known(_owner.result);
                if(!_owner.Office.Harvest(cell))
                {
                    PaintTray();
                    _owner.Port.instructions.text="还要 "+IslandGameSession.Clock(IslandLife.Incubation-c.age)+"。"+
                        (c.island==_owner.port&&!c.cleaned?"\n在苗架旁按住 R 刷藻。":"\n去别处逛逛，它会继续生长。");
                    return;
                }
                PaintTray();
                _owner.Port.instructions.text=first?"新发现  ·  +450 贝币\n已永久加入建造图册。":"移出已收录的珊瑚，腾出一个空位。";
            }
            else
            {
                if(!_owner.Office.Plant(_owner.port,_owner.mother,_owner.father,cell)){_owner.Port.instructions.text="先选两株已经长成的不同亲本。";return;}
                PaintTray();_owner.Port.instructions.text="插好了！回浅滩能看见幼株。\n随时可离开，75 秒后回来收取。";
            }
            if(_owner.nursery)_owner.ShoreFeature.PlotGarden();
        }
        internal void PlantRackModels()
        {
            for(int i=0;i<8;i++)
            {
                _owner.sprigs[i]=null;
                var c=_owner.Office.Cell(i);
                if(c==null||c.island!=_owner.port)continue;
                var t=IslandGameSession.Instantiate(_owner.holiday.reefs[c.product],_owner.nursery.transform,false).transform;
                t.GetComponent<Collider>().enabled=false;
                var offset=Quaternion.Euler(0,i*45,0)*Vector3.forward*2.4f;
                t.position=_owner.ShoreFeature.SeaBed(_owner.reef+offset,out var pt)?pt:_owner.reef+offset;
                t.localRotation=Quaternion.Euler(0,32*i,0);
                _owner.sprigs[i]=t;
            }
        }
        internal void GrowRack()
        {
            for(int i=0;i<8;i++)
            {
                if(!_owner.sprigs[i])continue;
                var c=_owner.Office.Cell(i);
                if(c!=null)_owner.sprigs[i].localScale=Vector3.one*(.25f+.72f*c.age/IslandLife.Incubation+(c.cleaned?.12f:0));
            }
        }
        int NearestCell()
        {
            int k=-1;
            float distance=float.PositiveInfinity;
            for(int i=0;i<8;i++)
            {
                if(!_owner.sprigs[i])continue;
                var c=_owner.Office.Cell(i);
                if(c==null||c.cleaned||c.age>=IslandLife.Incubation)continue;
                float d=Vector3.Distance(_owner.sprigs[i].position,_owner.host.transform.position);
                if(d<distance){k=i;distance=d;}
            }
            return k;
        }
        internal void ShowRackMarker()
        {
            int i=NearestCell();
            if(i<0)return;
            var t=_owner.sprigs[i];
            _owner.Port.bubble.SetActive(true);
            _owner.Port.Locate(_owner.walk.sceneCamera,t.position+Vector3.up*1.25f);
            bool near=Vector3.Distance(t.position,_owner.host.transform.position)<3.5f&&_owner.host.IsInSea;
            _owner.Port.bubbleLabel.text=near?"按住 R  清理 "+(i+1)+" 号":"育种架  ·  "+(i+1)+" 号";
            _owner.Port.progress.fillAmount=_owner.Office.Cell(i).care/1.25f;
            PortView.Paint(_owner.Port.stamp,15);
        }
        internal void TendRack(Keyboard kb)
        {
            if(!_owner.host.IsInSea||kb?.rKey.isPressed!=true)return;
            int i=NearestCell();
            if(i<0||Vector3.Distance(_owner.sprigs[i].position,_owner.host.transform.position)>3.5f)return;
            if(_owner.Office.Polish(_owner.port,i,Time.deltaTime))_owner.Notify("幼株生长提前 40 秒","清理好了");
        }
    }
}
