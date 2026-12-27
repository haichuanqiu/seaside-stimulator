using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ShoreBackpackController
    {
        readonly IslandPlay _owner;
        internal ShoreBackpackController(IslandPlay _owner) => this._owner = _owner;

        Item pressed;
        Vector2 pressPosition;
        VisualElement pack,dragArt;

        internal int Quantity(Item item)=>item switch
        {
            Item.Seed or Item.Coconut or (>=Item.Branch and <Item.Kayak) when _owner.data.creative => -1,
            Item.Shell=>_owner.data.shells,Item.Fish=>_owner.data.fish,Item.Seed=>_owner.data.seeds,Item.Coconut=>_owner.data.coconuts,
            Item.Kayak=>-1,
            >=Item.Reef=>StoredCount(item),
            >=Item.Young=>_owner.Garden.young[(int)item-(int)Item.Young],
            >=Item.Branch=>_owner.Garden.pieces[(int)item-(int)Item.Branch],
            _=>-1
        };
        int StoredCount(Item item)
        {
            int count=0;
            foreach(var reef in _owner.Garden.stored)if(ReefStack.Key(reef)==item)count++;
            return count;
        }
        string ReefColors(Item item)
        {
            int mask=ReefStack.Colors(item);
            string result="";
            for(int i=0;i<4;i++)if((mask&(1<<i))!=0)
                result+=(result.Length==0?"":"·")+_owner.reefText.colors[i];
            return result;
        }
        internal string ItemName(Item item)=>item==Item.Kayak?"皮划艇":item==Item.Watch?"怀表":item>=Item.Reef?ReefColors(item)+" "+_owner.reefText.forms[ReefStack.Shape(item)]:item<Item.Branch?_owner.words.kit.names[(int)item]:
            _owner.ReefUIFeature.Species(((int)item-(int)Item.Branch)%24)+(item<Item.Young?_owner.reefText.pieces:_owner.reefText.young);
        string Describe(Item item)
        {
            if(item==Item.Empty)return "";
            if(item==Item.Kayak)return "皮划艇    面向水面放下，下艇自动收回。";
            if(item==Item.Watch)return "怀表    选中后滚动滚轮调节时间，再按同一数字键收起。";
            var count=Quantity(item);
            string info=item>=Item.Reef?_owner.reefText.put:item<Item.Branch?_owner.words.kit.usage[(int)item]:item<Item.Young?_owner.reefText.stages[1]:_owner.reefText.stages[2];
            return ItemName(item)+(count>=0?" × "+count:"")+"      "+info+(!_owner.data.creative && ResortPayments.Price(item)>0?"    $"+ResortPayments.Price(item):"");
        }
        internal void DrawStack(MeshGenerationContext ctx,Item item)
        {
            if(item==Item.Empty||item==Item.Watch||item==Item.Seed||item==Item.Coconut)return;
            if(item==Item.Kayak)
            {
                var rect=ctx.visualElement.contentRect;
                var p=ctx.painter2D;
                float unit=Mathf.Min(rect.width,rect.height)/48;
                if(unit<=0)return;
                Vector2 At(float x,float y)=>rect.center+new Vector2(x,y)*unit;
                p.lineWidth=2*unit;p.strokeColor=new Color32(30,74,70,255);
                p.BeginPath();p.MoveTo(At(-17,17));
                p.BezierCurveTo(At(-15,-2),At(-2,-15),At(17,-17));
                p.BezierCurveTo(At(15,2),At(2,15),At(-17,17));
                p.fillColor=new Color32(255,161,57,255);p.Fill();p.Stroke();
                p.BeginPath();p.Arc(rect.center,5*unit,0,360);p.fillColor=p.strokeColor;p.Fill();
                p.BeginPath();p.MoveTo(At(-12,-12));p.LineTo(At(12,12));p.Stroke();
                p.lineWidth=5*unit;
                p.BeginPath();p.MoveTo(At(-15,-15));p.LineTo(At(-9,-9));p.MoveTo(At(15,15));p.LineTo(At(9,9));p.Stroke();
                return;
            }
            if(item>=Item.Reef)
            {
                int mask=ReefStack.Colors(item);
                var box=ctx.visualElement.contentRect;
                var pen=ctx.painter2D;
                float radius=Mathf.Min(3.2f,box.width/11f);
                if(radius<=0)return;
                float x=box.xMin+radius;
                for(int i=0;i<4;i++)
                {
                    if((mask&(1<<i))==0)continue;
                    pen.BeginPath();
                    pen.Arc(new Vector2(x,box.yMax-radius),radius,0,360);
                    pen.fillColor=IslandPlay.pigmentDots[i];pen.Fill();
                    pen.lineWidth=.9f;pen.strokeColor=new Color32(56,64,61,210);pen.Stroke();
                    x+=radius*2.5f;
                }
                return;
            }
            if(item==Item.Fish){IslandPlay.DrawFish(ctx);return;}
            if(item==Item.Shell){IslandPlay.DrawShell(ctx);return;}
            if(item<Item.Branch)
            {
                _owner.ShoreUIFeature.DrawItem(ctx,item switch{Item.Rod=>"rod",Item.Can=>"water",Item.Brush=>"brush",
                    Item.Rack=>"fish",Item.Rock=>"can",_=>"tongs"});
                return;
            }
        }

        internal void SetStackImage(VisualElement art,Item item)
        {
            art.EnableInClassList("pocketIcon",item==Item.Watch);
            art.style.backgroundImage=item==Item.Watch?StyleKeyword.Null:StyleKeyword.None;
            art.style.unityBackgroundImageTintColor=Color.white;
            if(item==Item.Seed||item==Item.Coconut)
                art.style.backgroundImage=_owner.designs[item==Item.Seed?6:8].icon;
            else if(item>=Item.Reef&&item<Item.Kayak)
                art.style.backgroundImage=new StyleBackground(ReefStack.Icon(item)??_owner.coralIcons[48+ReefStack.Shape(item)]);
            else if(item>=Item.Branch&&item<Item.Reef)
                art.style.backgroundImage=new StyleBackground(_owner.coralIcons[(int)item-(int)Item.Branch]);
        }

        internal void SetupBag()
        {
            _owner.Belt.Sync(Quantity);
            pack=_owner.ui.Q("pack");dragArt=_owner.ui.Q("dragArt");
            dragArt.generateVisualContent+=ctx=>DrawStack(ctx,pressed);
            _owner.ShoreUIFeature.Label("packTitle",_owner.words.kit.title);
            _owner.ShoreUIFeature.Bind("sellCatch",_owner.ShoreUIFeature.SellCatch);
            _owner.ShoreUIFeature.Bind("packClose",CloseBag);
            _owner.ShoreUIFeature.Bind("prevPage",()=>TurnPage(-1));_owner.ShoreUIFeature.Bind("nextPage",()=>TurnPage(1));
            for(int i=0;i<Hotbar.Size;i++)
            {
                int index=i;
                _owner.quick[i]=new IslandPlay.Cell(_owner,_owner.ui.Q("slot"+i));
                _owner.ShoreUIFeature.Bind("slot"+i,()=>SelectItem(index));
                _owner.bindings[i]=BindCell("bindings",i);
            }
            for(int i=0;i<IslandPlay.PageSize;i++)_owner.storage[i]=BindCell("storage",Hotbar.Size+i);
            pack.RegisterCallback<PointerMoveEvent>(e=>{
                if(pressed==Item.Empty||Vector2.Distance(pressPosition,e.position)<5)return;
                dragArt.style.left=e.localPosition.x-18;dragArt.style.top=e.localPosition.y-15;
                _owner.ShoreUIFeature.Show("dragArt",true);
            });
            pack.RegisterCallback<PointerUpEvent>(e=>{
                if(e.button!=0)return;
                if(pressed!=Item.Empty&&Vector2.Distance(pressPosition,e.position)>=5)
                {
                    int destination=DropAddress(e.position);
                    if(destination>=0)Assign(destination);
                    else ClearSelection();
                }
                CancelDrag();
            });
            pack.RegisterCallback<PointerCancelEvent>(_=>ClearSelection());
            _owner.RefreshBelt();
        }
        int Address(int slot)=>slot<Hotbar.Size?slot:slot+_owner.bagPage*IslandPlay.PageSize;
        int DropAddress(Vector2 position)
        {
            for(int i=0;i<_owner.bindings.Length;i++)
                if(_owner.bindings[i].root.worldBound.Contains(position))return i;
            for(int i=0;i<_owner.storage.Length;i++)
                if(_owner.storage[i].root.worldBound.Contains(position))return Address(Hotbar.Size+i);
            return -1;
        }
        IslandPlay.Cell BindCell(string parent,int slot)
        {
            var root=_owner.ui.Q(parent)[slot<Hotbar.Size?slot:slot-Hotbar.Size];
            var cell=new IslandPlay.Cell(_owner,root);
            root.RegisterCallback<PointerEnterEvent>(_=>{
                _owner.hover=Address(slot);_owner.ShoreUIFeature.Label("itemDetail",Describe(cell.item!=Item.Empty?cell.item:_owner.chosen));
            });
            root.RegisterCallback<PointerLeaveEvent>(_=>{_owner.hover=-1;_owner.ShoreUIFeature.Label("itemDetail",Describe(_owner.chosen));});
            root.RegisterCallback<PointerDownEvent>(e=>{
                if(_owner.Leading)return;
                int address=Address(slot);
                if(e.button==1)
                {
                    if(slot<Hotbar.Size&&cell.item!=Item.Empty)
                    {
                        int empty=Array.IndexOf(_owner.Belt.pack,Item.Empty,_owner.bagPage*IslandPlay.PageSize,IslandPlay.PageSize);
                        if(empty<0)empty=Array.IndexOf(_owner.Belt.pack,Item.Empty);
                        if(empty>=0){_owner.source=slot;_owner.bagPage=empty/IslandPlay.PageSize;Assign(Hotbar.Size+empty);}
                    }
                    else ClearSelection();
                    return;
                }
                if(e.button!=0)return;
                if(_owner.source>=0){Assign(address);return;}
                if(cell.item==Item.Empty)return;
                _owner.source=address;pressed=cell.item;pressPosition=e.position;
                SetStackImage(dragArt,pressed);
                dragArt.MarkDirtyRepaint();
                UpdatePack();
            });
            return cell;
        }
        void CancelDrag(){pressed=Item.Empty;_owner.ShoreUIFeature.Show("dragArt",false);}
        internal void SelectItem(int slot)
        {
            if(_owner.modal)return;

            if(slot==_owner.Belt.active)slot=-1;
            _owner.Belt.active=slot;_owner.RefreshBelt();_owner.ReefUIFeature.RefreshHand();
        }
        void ClearSelection()
        {
            _owner.source=-1;
            CancelDrag();
            UpdatePack();
        }
        internal void Assign(int destination)
        {
            var before=_owner.held;
            bool moved=_owner.Belt.Move(_owner.source,destination);
            if(before!=_owner.held){_owner.ReefUIFeature.RefreshHand();}
            ClearSelection();
            if(!moved)return;
            _owner.RefreshBelt();_owner.Save();
        }
        internal void CloseBag()
        {
            CancelDrag();_owner.modal=_owner.bagOpen=false;_owner.ShoreUIFeature.Show("pack",false);_owner.ShoreUIFeature.Show("foot",true);_owner.SyncPointer();
        }
        void TurnPage(int step)
        {
            _owner.bagPage=Mathf.Clamp(_owner.bagPage+step,0,_owner.Pages-1);_owner.hover=-1;UpdatePack();
        }
        internal void UpdatePack()
        {
            _owner.bagPage=Mathf.Clamp(_owner.bagPage,0,_owner.Pages-1);
            _owner.ShoreUIFeature.Show("sellCatch",_owner.data.Sale>0);
            if(_owner.data.Sale>0)_owner.ShoreUIFeature.Label("sellCatch",string.Format(_owner.words.desk.sell,_owner.data.Sale.ToString("N0")));
            _owner.ShoreUIFeature.Label("itemDetail",Describe(_owner.chosen));
            _owner.ShoreUIFeature.Label("pageNum",(_owner.bagPage+1)+" / "+_owner.Pages);
            _owner.ShoreUIFeature.Show("prevPage",_owner.Pages>1);_owner.ShoreUIFeature.Show("nextPage",_owner.Pages>1);_owner.ShoreUIFeature.Show("pageNum",_owner.Pages>1);
            _owner.ui.Q("prevPage").SetEnabled(_owner.bagPage>0);_owner.ui.Q("nextPage").SetEnabled(_owner.bagPage<_owner.Pages-1);
            for(int i=0;i<IslandPlay.PageSize;i++)
            {
                int n=_owner.bagPage*IslandPlay.PageSize+i;
                var item=_owner.Belt.pack[n];
                _owner.storage[i].Display(item,false);
                _owner.storage[i].root.EnableInClassList("chosen",item!=Item.Empty&&item==_owner.chosen);
            }
            for(int i=0;i<_owner.bindings.Length;i++)
            {
                _owner.bindings[i].Display(_owner.Belt.slots[i],i==_owner.Belt.active);
                _owner.bindings[i].root.EnableInClassList("chosen",_owner.source==i);
            }
        }
    }
}
