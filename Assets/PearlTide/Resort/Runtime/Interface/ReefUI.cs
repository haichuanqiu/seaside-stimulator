using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace PearlResort
{
    public partial class IslandPlay
    {
        [Serializable] public class ReefWords
        {
            public string[] species,colors,forms,land,water,stages;
            public string supported,shore,blocked,only,brush,picked,born,loose,dive,landBack,plant,clear,gather,move,put,
                diveHint,zone,bag,pieces,young,waiting,clean,empty,ready,tomorrow,place,search,full,none,inspect,swimHint,swim,swimTip,surface;
        }
        ReefWords reefText;

        GameObject heldObject;
        string Species(int n)=>reefText.colors[n%4]+reefText.species[n/4];
        internal void WarnSupported()=>Toast(reefText.supported);
        string NameOf(Reef r)=>r.stage switch{
            ReefStage.Loose=>Species(r.stock[0])+reefText.loose,
            ReefStage.Colony or ReefStage.Giant=>reefText.forms[(int)r.form],
            _=>reefText.stages[(int)r.stage]};
        string Progress(Reef r)
        {
            
            if(r.Dirty(Garden.dawn))return held==Item.Brush?reefText.clear:reefText.brush;
            if(r.Rack&&!r.Mature)return r.Count<r.Capacity?reefText.plant:reefText.tomorrow;
            if(r.Mature)return r.stage==ReefStage.Nursery?reefText.gather:r.stage==ReefStage.Colony?reefText.ready:reefText.full;
            if(r.stage==ReefStage.Base&&r.stock.Count<4 || r.stage==ReefStage.Nursery&&r.stock.Count==0)return reefText.plant;
            return reefText.tomorrow+"  "+r.age+(r.stage==ReefStage.Giant?"/3":"/2");
        }
        CoralIndicators indicators;

        internal void ReportGrowth(Reef site)
        {
            if(site.stage==ReefStage.Colony)Toast(string.Format(words.formed,NameOf(site)));
            else if(site.cleaned==Garden.dawn)Toast(string.Format(words.reefDay,site.age));
        }

        internal void PresentCoralIndicators()
        {
            bool active=submerged&&!building&&!modal&&!MenuVisible;
            bool harvesting=active&&held==Item.Tongs;
            bool brushing=active&&held==Item.Brush;
            string caption="";
            if(harvesting)
                caption=aimedPlug==null||target==null?words.canPick:target.Rack?
                    Species(aimedPlug.value):NameOf(target);
            else if(brushing&&target!=null&&!target.Rack)
                caption=reefText.clear+"   "+target.CleanCount(Garden.dawn)+" / "+target.PartCount;
            indicators.Present(eye,beach,diver,Garden,aimedPlug,harvesting,brushing,Scrubbing,brush.Progress,caption);
        }

        void SetupTools()
        {
            indicators=new CoralIndicators(ui);
            reefText=words.reef;
            SetupBag();
            for(int i=0;i<Reef.RackSize;i++)
            {
                int cell=i;
                Bind("plug"+i,()=>PickMaterial(cell));
            }
            WaterControls(false);
        }
        void WaterControls(bool water)
        {
            RefreshHand();
        }
        void RefreshHand()
        {
            handTurn=0;
            if(heldObject)Destroy(heldObject);
            var index=(int)held;
            if(index==0||held>Item.Tongs&&held<Item.Branch||diving&&(held==Item.Rod||held==Item.Can))return;
            var t=new GameObject("Tool").transform;
            heldObject=t.gameObject;
            t.SetParent(playerRig.GetBoneTransform(HumanBodyBones.RightHand),false);
            t.localRotation=Quaternion.Euler(75,0,0);
            if(held>=Item.Branch&&held<Item.Reef)
            {
                int v=(index-(int)Item.Branch)%24;
                Sculpture(t,held>=Item.Young?v/4:7+v/4,v%4,Vector3.zero,Vector3.one*(held>=Item.Young?.31f:.16f),0);
            }
            if(index==4)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var handle=Shape(t,new Vector3(side*.02f,-.02f,0),new Vector3(.017f,.32f,.017f),"526D70");
                    handle.transform.localRotation=Quaternion.Euler(0,0,side*16);
                    Shape(t,new Vector3(side*.055f,-.14f,0),new Vector3(.026f,.095f,.025f),"D69954")
                        .transform.localRotation=handle.transform.localRotation;
                }
            }
            if(index==1)
            {
                Shape(t,Vector3.zero,new Vector3(.034f,.35f,.035f),"D4995C");
                Shape(t,Vector3.up*.18f,new Vector3(.106f,.085f,.04f),"C69051");
                for(int i=-4;i<=4;i++)Shape(t,new Vector3(.011f*i,.18f,.042f),new Vector3(.009f,.078f,.053f),"FFF1BB");
            }
            if(index==2){
                Shape(t,Vector3.up*.82f,new Vector3(.021f,1.92f,.021f),"395455");
                Shape(t,Vector3.zero,new Vector3(.048f,.4f,.048f),"996236");
            }
            if(index==3){
                Shape(t,Vector3.down*.21f,new Vector3(.33f,.13f,.33f),"468D80",PrimitiveType.Cylinder);
                Shape(t,new Vector3(0,-.16f,.23f),new Vector3(.08f,.08f,.27f),"65B3A2");
            }
        }
        internal void DiveHud(bool placing)
        {
            if(Leading){Show("act",false);Show("reticle",false);return;}

            if(!submerged)
            {
                Show("act",false);
                Show("notice",Time.unscaledTime<noticeUntil);
                Show("reticle",false);return;
            }
            Show("notice",Time.unscaledTime<noticeUntil);
            if(Scrubbing)return;
            bool found=target!=null&&!placing;
            if(!placing&&(held==Item.Brush||held==Item.Tongs))
            {
                bool ready=found&&aimedPlug!=null;
                Show("act",ready);ui.Q("act").SetEnabled(ready);
                Label("act",held==Item.Brush?reefText.clear:found&&target.Rack?reefText.gather:words.holdReef);
                Show("reticle",true);
                return;
            }
            bool usable=found&&(held==Item.Tongs||target.Rack||target.Dirty(Garden.dawn)||
                target.stage==ReefStage.Base&&target.Count<target.Capacity);
            Show("act",placing||usable);ui.Q("act").SetEnabled(!placing||legal);
            Label("act",placing?legal?reefText.put+(ReefCost>0&&carrying==null?"   $"+ReefCost:""):reefText.blocked:held==Item.Tongs?reefText.move:
                found&&target.Rack&&(target.Dirty(Garden.dawn)||!target.Mature&&target.Count==target.Capacity)?reefText.inspect:found?Progress(target):"");
            Show("reticle",true);
        }
        Reef nurserySite;
        BrushAction brush;
        bool Scrubbing => brush && brush.Active;

        internal void CollectReef(Reef site,Plug plug)
        {
            AimPlug(null);
            if(site.Rack)
            {
                if(!Garden.Harvest(site,plug))return;
                RollEcho();
                Receive(Gain.Coral,coral:Item.Young+plug.value);
                DrawReef(site);
            }
            else
            {
                if(!Garden.Store(site))return;
                Destroy(site.view);site.view=null;
                Receive(Gain.Coral,coral:ReefStack.Key(site));
            }
            target=null;
            Save();
        }

        void OpenPouch(Reef site)
        {
            nurserySite=site;
            modal=true;SyncPointer();
            Show("shade",true);Show("confirm",false);
            Show("act",false);Show("notice",false);Show("reticle",false);
            ui.Q("sheet").AddToClassList("reefSheet");
            ui.Q("content").Clear();
            Show("content",false);Show("nursery",true);
            Label("heading",NameOf(site)+"    "+site.Count+" / "+site.Capacity);
            for(int i=0;i<Reef.RackSize;i++)
            {
                var slot=ui.Q<Button>("plug"+i);
                slot.style.display=i<site.Capacity?DisplayStyle.Flex:DisplayStyle.None;
                if(i>=site.Capacity)continue;
                var plug=site.Rack?site.plugs.Find(p=>p.cell==i):null;
                Item item=site.Rack?(plug==null?Item.Empty:Item.Branch+plug.value):
                    (i<site.Count?Item.Young+site.stock[i]:Item.Empty);
                bool free=item==Item.Empty;
                slot.Clear();
                slot.text=free?"+":"";
                slot.tooltip=free?reefText.plant:ItemName(item);
                slot.EnableInClassList("free",free);
                var part=site.Rack?plug:site.plugs.Find(p=>p.cell==i);
                bool mature=plug!=null&&plug.days>=2;
                slot.EnableInClassList("ready",mature);
                slot.EnableInClassList("fouled",part!=null&&site.Dirty(Garden.dawn)&&part.Dirty(Garden.dawn));
                if(!free)AddCoralIcon(slot,item,mature?words.canPick:(site.Rack?plug.days:site.age)+"/2");
            }
        }

        void AddCoralIcon(Button button,Item item,string caption)
        {
            var art=new VisualElement{pickingMode=PickingMode.Ignore};
            art.AddToClassList("toolArt");
            SetStackImage(art,item);
            if(item<Item.Branch)art.generateVisualContent+=ctx=>DrawStack(ctx,item);
            button.Add(art);
            if(caption==null)return;
            var badge=new Label(caption){pickingMode=PickingMode.Ignore};
            badge.AddToClassList("badge");button.Add(badge);
        }

        void PickMaterial(int cell)
        {
            var site=nurserySite;
            if(site!=null&&site.Rack)
            {
                var plug=site.plugs.Find(p=>p.cell==cell);
                if(plug!=null&&plug.Dirty(Garden.dawn))
                {
                    Toast(reefText.brush);
                    Close();
                    return;
                }
            }
            if(site==null||!ui.Q("plug"+cell).ClassListContains("free"))return;
            var content=ui.Q("content");
            content.Clear();
            Show("nursery",false);Show("content",true);
            Label("heading",site.Rack?reefText.pieces:reefText.young);
            var samples=new VisualElement();
            samples.AddToClassList("samples");
            content.Add(samples);
            for(int i=0;i<24;i++)
            {
                int value=i;
                Item item=(site.Rack?Item.Branch:Item.Young)+value;
                int count=Quantity(item);
                if(count<1)continue;
                var button=new Button(()=>{
                    bool planted=site.Rack?Garden.PlantAt(site,cell,value,Garden.dawn):Garden.Insert(site,value,Garden.dawn);
                    if(!planted)return;
                    DrawReef(site);RollEcho();Save();OpenPouch(site);
                }){tooltip=ItemName(item)};
                button.AddToClassList("sample");
                AddCoralIcon(button,item,count.ToString());
                samples.Add(button);
            }
            if(samples.childCount==0)samples.Add(new Label(site.Rack?reefText.empty:reefText.none));
            Offer(site.Rack?words.backToRack:words.backToRock,()=>OpenPouch(site));
        }
    }
}
