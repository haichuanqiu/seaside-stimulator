using System;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace PearlResort
{
    internal sealed class ShoreReefUIController
    {
        readonly IslandPlay _owner;
        internal ShoreReefUIController(IslandPlay _owner) => this._owner = _owner;

        internal string Species(int n)=>_owner.reefText.colors[n%4]+_owner.reefText.species[n/4];
        internal string NameOf(Reef r)=>r.stage switch{
            ReefStage.Loose=>Species(r.stock[0])+_owner.reefText.loose,
            ReefStage.Colony or ReefStage.Giant=>_owner.reefText.forms[(int)r.form],
            _=>_owner.reefText.stages[(int)r.stage]};
        internal string Progress(Reef r)
        {

            if(r.Dirty(_owner.Garden.dawn))return _owner.held==Item.Brush?_owner.reefText.clear:_owner.reefText.brush;
            if(r.Rack&&!r.Mature)return r.Count<r.Capacity?_owner.reefText.plant:_owner.reefText.tomorrow;
            if(r.Mature)return r.stage==ReefStage.Nursery?_owner.reefText.gather:r.stage==ReefStage.Colony?_owner.reefText.ready:_owner.reefText.full;
            if(r.stage==ReefStage.Base&&r.stock.Count<4 || r.stage==ReefStage.Nursery&&r.stock.Count==0)return _owner.reefText.plant;
            return _owner.reefText.tomorrow+"  "+r.age+(r.stage==ReefStage.Giant?"/3":"/2");
        }

        internal void SetupTools()
        {
            _owner.indicators=new CoralIndicators(_owner.ui);
            _owner.reefText=_owner.words.reef;
            _owner.BackpackFeature.SetupBag();
            for(int i=0;i<Reef.RackSize;i++)
            {
                int cell=i;
                _owner.ShoreUIFeature.Bind("plug"+i,()=>PickMaterial(cell));
            }
            WaterControls(false);
        }
        internal void WaterControls(bool water)
        {
            RefreshHand();
        }
        internal void RefreshHand()
        {
            
            if(_owner.heldObject)IslandPlay.Destroy(_owner.heldObject);
            var index=(int)_owner.held;
            if(_owner.held==Item.Kayak||index==0||_owner.held>Item.Tongs&&_owner.held<Item.Branch||_owner.diving&&(_owner.held==Item.Rod||_owner.held==Item.Can))return;
            var t=new GameObject("Tool").transform;
            _owner.heldObject=t.gameObject;
            t.SetParent(_owner.playerRig.GetBoneTransform(HumanBodyBones.RightHand),false);
            t.localRotation=Quaternion.Euler(75,0,0);
            if(_owner.held>=Item.Branch&&_owner.held<Item.Reef)
            {
                int v=(index-(int)Item.Branch)%24;
                _owner.ReefViewFeature.Sculpture(t,_owner.held>=Item.Young?v/4:7+v/4,v%4,Vector3.zero,Vector3.one*(_owner.held>=Item.Young?.31f:.16f),0);
            }
            if(index==4)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    var handle=_owner.ShoreWorldFeature.Shape(t,new Vector3(side*.02f,-.02f,0),new Vector3(.017f,.32f,.017f),"526D70");
                    handle.transform.localRotation=Quaternion.Euler(0,0,side*16);
                    _owner.ShoreWorldFeature.Shape(t,new Vector3(side*.055f,-.14f,0),new Vector3(.026f,.095f,.025f),"D69954")
                        .transform.localRotation=handle.transform.localRotation;
                }
            }
            if(index==1)
            {
                _owner.ShoreWorldFeature.Shape(t,Vector3.zero,new Vector3(.034f,.35f,.035f),"D4995C");
                _owner.ShoreWorldFeature.Shape(t,Vector3.up*.18f,new Vector3(.106f,.085f,.04f),"C69051");
                for(int i=-4;i<=4;i++)_owner.ShoreWorldFeature.Shape(t,new Vector3(.011f*i,.18f,.042f),new Vector3(.009f,.078f,.053f),"FFF1BB");
            }
            if(index==2){
                _owner.ShoreWorldFeature.Shape(t,Vector3.up*.82f,new Vector3(.021f,1.92f,.021f),"395455");
                _owner.ShoreWorldFeature.Shape(t,Vector3.zero,new Vector3(.048f,.4f,.048f),"996236");
            }
            if(index==3){
                _owner.ShoreWorldFeature.Shape(t,Vector3.down*.21f,new Vector3(.33f,.13f,.33f),"468D80",PrimitiveType.Cylinder);
                _owner.ShoreWorldFeature.Shape(t,new Vector3(0,-.16f,.23f),new Vector3(.08f,.08f,.27f),"65B3A2");
            }
        }
        Reef nurserySite;

        internal void OpenPouch(Reef site)
        {
            nurserySite=site;
            _owner.modal=true;_owner.SyncPointer();
            _owner.ShoreUIFeature.Show("shade",true);_owner.ShoreUIFeature.Show("confirm",false);
            _owner.ShoreUIFeature.Show("act",false);_owner.ShoreUIFeature.Show("notice",false);_owner.ShoreUIFeature.Show("reticle",false);
            _owner.ui.Q("sheet").AddToClassList("reefSheet");
            _owner.ui.Q("content").Clear();
            _owner.ShoreUIFeature.Show("content",false);_owner.ShoreUIFeature.Show("nursery",true);
            _owner.ShoreUIFeature.Label("heading",NameOf(site)+"    "+site.Count+" / "+site.Capacity);
            for(int i=0;i<Reef.RackSize;i++)
            {
                var slot=_owner.ui.Q<Button>("plug"+i);
                slot.style.display=i<site.Capacity?DisplayStyle.Flex:DisplayStyle.None;
                if(i>=site.Capacity)continue;
                var plug=site.Rack?site.plugs.Find(p=>p.cell==i):null;
                Item item=site.Rack?(plug==null?Item.Empty:Item.Branch+plug.value):
                    (i<site.Count?Item.Young+site.stock[i]:Item.Empty);
                bool free=item==Item.Empty;
                slot.Clear();
                slot.text=free?"+":"";
                slot.tooltip=free?_owner.reefText.plant:_owner.BackpackFeature.ItemName(item);
                slot.EnableInClassList("free",free);
                var part=site.Rack?plug:site.plugs.Find(p=>p.cell==i);
                bool mature=plug!=null&&plug.days>=2;
                slot.EnableInClassList("ready",mature);
                slot.EnableInClassList("fouled",part!=null&&site.Dirty(_owner.Garden.dawn)&&part.Dirty(_owner.Garden.dawn));
                if(!free)AddCoralIcon(slot,item,mature?_owner.words.canPick:(site.Rack?plug.days:site.age)+"/2");
            }
        }

        void AddCoralIcon(Button button,Item item,string caption)
        {
            var art=new VisualElement{pickingMode=PickingMode.Ignore};
            art.AddToClassList("toolArt");
            _owner.BackpackFeature.SetStackImage(art,item);
            if(item<Item.Branch)art.generateVisualContent+=ctx=>_owner.BackpackFeature.DrawStack(ctx,item);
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
                if(plug!=null&&plug.Dirty(_owner.Garden.dawn))
                {
                    _owner.ShoreUIFeature.Toast(_owner.reefText.brush);
                    _owner.Close();
                    return;
                }
            }
            if(site==null||!_owner.ui.Q("plug"+cell).ClassListContains("free"))return;
            var content=_owner.ui.Q("content");
            content.Clear();
            _owner.ShoreUIFeature.Show("nursery",false);_owner.ShoreUIFeature.Show("content",true);
            _owner.ShoreUIFeature.Label("heading",site.Rack?_owner.reefText.pieces:_owner.reefText.young);
            var samples=new VisualElement();
            samples.AddToClassList("samples");
            content.Add(samples);
            for(int i=0;i<24;i++)
            {
                int value=i;
                Item item=(site.Rack?Item.Branch:Item.Young)+value;
                int count=_owner.BackpackFeature.Quantity(item);
                if(count==0)continue;
                var button=new Button(()=>{
                    bool planted=site.Rack?_owner.Garden.PlantAt(site,cell,value,_owner.Garden.dawn):_owner.Garden.Insert(site,value,_owner.Garden.dawn);
                    if(!planted)return;
                    _owner.DrawReef(site);_owner.RollEcho();_owner.Save();OpenPouch(site);
                }){tooltip=_owner.BackpackFeature.ItemName(item)};
                button.AddToClassList("sample");
                AddCoralIcon(button,item,count<0?"":count.ToString());
                samples.Add(button);
            }
            if(samples.childCount==0)samples.Add(new Label(site.Rack?_owner.reefText.empty:_owner.reefText.none));
            _owner.ShoreUIFeature.Offer(site.Rack?_owner.words.backToRack:_owner.words.backToRock,()=>OpenPouch(site));
        }
    }
}
