using UnityEngine;
using UnityEngine.InputSystem;
using PearlTide.Life;

namespace PearlTide.Presentation
{
    public sealed partial class IslandGameSession
    {
        int mother=-1,father=-1,result=-1,gardenWait;
        readonly Transform[] sprigs=new Transform[8];
        void PlantInBuild(int i)
        {
            if(!Unlocked("tide-"+i))return;
            CloseHoliday();
            OpenBuild();
            if(build.IsEditing)build.BeginPlacement("tide-"+i);
        }
        void BindTray()
        {
            Port.backToBook.onClick.AddListener(()=>OpenHoliday(2));
            Port.useCoral.onClick.AddListener(()=>PlantInBuild(result));
            for(int i=0;i<4;i++)
            {
                int k=i;
                Port.parents[i].onClick.AddListener(()=>{
                    if(!Office.Grown(Ports[k])){Port.instructions.text="要先养成"+ReefNames[k]+"。\n到它的原生岛采苗。";return;}
                    if(mother<0||father>=0){mother=k;father=-1;}
                    else if(k==mother)mother=-1;else father=k;
                    result=IslandLife.Pair(mother,father);
                    PaintTray();
                });
            }
            for(int i=0;i<8;i++){int k=i;Port.plugs[i].onClick.AddListener(()=>TendCell(k));}
            for(int i=0;i<6;i++)
            {
                int k=i+4;
                Port.offspring[i].onClick.AddListener(()=>{
                    for(int x=0;x<4;x++)for(int y=x+1;y<4;y++)
                        if(IslandLife.Pair(x,y)==k){mother=x;father=y;}
                    result=k;PaintTray();
                });
            }
        }
        void OpenTray()
        {
            mother=father=result=-1;
            Port.tray.SetActive(true);Port.journal.SetActive(false);PaintTray();
        }
        void PaintTray()
        {
            var cream=new Color32(249,232,200,255);
            var ripe=new Color32(255,203,99,255);
            var muted=new Color32(167,188,172,255);
            var sea=new Color32(187,226,217,255);
            for(int i=0;i<4;i++)Port.parents[i].image.color=mother==i||father==i?ripe:Office.Grown(Ports[i])?cream:muted;
            for(int i=0;i<8;i++)
            {
                var c=Office.Cell(i);
                bool ready=c!=null&&c.age>=IslandLife.Incubation;
                Port.plugs[i].image.color=ready?ripe:c==null?sea:cream;
                Port.strains[i].enabled=c!=null;
                if(c!=null)Port.strains[i].sprite=Port.outputs[c.product-4].sprite;
                Port.cells[i].text=c==null?"空位 "+(i+1):ready?"收取":Clock(IslandLife.Incubation-c.age);
            }
            for(int i=0;i<6;i++)
            {
                Port.outputs[i].color=Office.Known(i+4)?Color.white:new Color(.19f,.35f,.3f,.45f);
                Port.offspring[i].image.color=result==i+4?ripe:cream;
            }
            bool own=result>=4 && Office.Known(result);
            Port.useCoral.gameObject.SetActive(own);
            Port.recipe.text=own?ReefNames[result]:mother<0?"今天想种什么？":
                ReefNames[mother].Replace("珊瑚","")+"  ×  "+(father<0?"？":ReefNames[father].Replace("珊瑚",""));
            Port.instructions.text=own?"新品种已永久收录。\n可在任意岛屿反复布置。":
                result<4?"亲本在原生岛长成后就能扦插。\n点下方剪影查看搭配。":
                !Office.Grown(Ports[mother])||!Office.Grown(Ports[father])?"先养成这两种珊瑚。\n回图鉴可以查它们的原生岛。":
                "点一个空位，亲本会保留。\n在海中除藻能让它提早成熟。";
        }
        void TendCell(int cell)
        {
            var c=Office.Cell(cell);
            if(c!=null)
            {
                mother=c.left;father=c.right;result=c.product;
                bool first=!Office.Known(result);
                if(!Office.Harvest(cell))
                {
                    PaintTray();
                    Port.instructions.text="还要 "+Clock(IslandLife.Incubation-c.age)+"。"+
                        (c.island==port&&!c.cleaned?"\n在苗架旁按住 R 刷藻。":"\n去别处逛逛，它会继续生长。");
                    return;
                }
                PaintTray();
                Port.instructions.text=first?"新发现  ·  +450 贝币\n已永久加入建造图册。":"移出已收录的珊瑚，腾出一个空位。";
            }
            else
            {
                if(!Office.Plant(port,mother,father,cell)){Port.instructions.text="先选两株已经长成的不同亲本。";return;}
                PaintTray();Port.instructions.text="插好了！回浅滩能看见幼株。\n随时可离开，75 秒后回来收取。";
            }
            if(nursery)PlotGarden();
        }
        void PlantRackModels()
        {
            for(int i=0;i<8;i++)
            {
                sprigs[i]=null;
                var c=Office.Cell(i);
                if(c==null||c.island!=port)continue;
                var t=Instantiate(holiday.reefs[c.product],nursery.transform,false).transform;
                t.GetComponent<Collider>().enabled=false;
                var offset=Quaternion.Euler(0,i*45,0)*Vector3.forward*2.4f;
                t.position=SeaBed(reef+offset,out var pt)?pt:reef+offset;
                t.localRotation=Quaternion.Euler(0,32*i,0);
                sprigs[i]=t;
            }
        }
        void GrowRack()
        {
            for(int i=0;i<8;i++)
            {
                if(!sprigs[i])continue;
                var c=Office.Cell(i);
                if(c!=null)sprigs[i].localScale=Vector3.one*(.25f+.72f*c.age/IslandLife.Incubation+(c.cleaned?.12f:0));
            }
        }
        int NearestCell()
        {
            int k=-1;
            float distance=float.PositiveInfinity;
            for(int i=0;i<8;i++)
            {
                if(!sprigs[i])continue;
                var c=Office.Cell(i);
                if(c==null||c.cleaned||c.age>=IslandLife.Incubation)continue;
                float d=Vector3.Distance(sprigs[i].position,host.transform.position);
                if(d<distance){k=i;distance=d;}
            }
            return k;
        }
        void ShowRackMarker()
        {
            int i=NearestCell();
            if(i<0)return;
            var t=sprigs[i];
            Port.bubble.SetActive(true);
            Port.Locate(build.sceneCamera,t.position+Vector3.up*1.25f);
            bool near=Vector3.Distance(t.position,host.transform.position)<3.5f&&host.IsInSea;
            Port.bubbleLabel.text=near?"按住 R  清理 "+(i+1)+" 号":"育种架  ·  "+(i+1)+" 号";
            Port.progress.fillAmount=Office.Cell(i).care/1.25f;
            PortView.Paint(Port.stamp,15);
        }
        void TendRack(Keyboard kb)
        {
            if(!host.IsInSea||kb?.rKey.isPressed!=true)return;
            int i=NearestCell();
            if(i<0||Vector3.Distance(sprigs[i].position,host.transform.position)>3.5f)return;
            if(Office.Polish(port,i,Time.deltaTime))Notify("幼株生长提前 40 秒","清理好了");
        }
    }
}
