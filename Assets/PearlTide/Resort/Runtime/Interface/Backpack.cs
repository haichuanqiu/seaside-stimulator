using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    public partial class IslandPlay
    {
        [Serializable] class KitWords
        {
            public string title,slot;
            public string[] names,usage;
        }
        const int PageSize=Hotbar.PageSize;
        Hotbar Belt=>data.hotbar;
        Item held=>Belt.active<0?Item.Empty:Belt.slots[Belt.active];
        bool bagOpen;
        int bagPage;
        int source=-1,hover=-1;
        Item chosen=>source<0?Item.Empty:Belt.At(source);
        Item pressed;
        Vector2 pressPosition;
        VisualElement pack,dragArt;
        readonly Cell[] quick=new Cell[Hotbar.Size],bindings=new Cell[Hotbar.Size],storage=new Cell[PageSize];

        int Quantity(Item item)=>item switch
        {
            Item.Shell=>data.shells,Item.Fish=>data.fish,Item.Seed=>data.seeds,Item.Coconut=>data.coconuts,
            >=Item.Reef=>StoredCount(item),
            >=Item.Young=>Garden.young[(int)item-(int)Item.Young],
            >=Item.Branch=>Garden.pieces[(int)item-(int)Item.Branch],
            _=>-1
        };
        int StoredCount(Item item)
        {
            int count=0;
            foreach(var reef in Garden.stored)if(ReefStack.Key(reef)==item)count++;
            return count;
        }
        string ReefColors(Item item)
        {
            int mask=ReefStack.Colors(item);
            string result="";
            for(int i=0;i<4;i++)if((mask&(1<<i))!=0)
                result+=(result.Length==0?"":"·")+reefText.colors[i];
            return result;
        }
        string ItemName(Item item)=>item==Item.Watch?"怀表":item>=Item.Reef?ReefColors(item)+" "+reefText.forms[ReefStack.Shape(item)]:item<Item.Branch?words.kit.names[(int)item]:
            Species(((int)item-(int)Item.Branch)%24)+(item<Item.Young?reefText.pieces:reefText.young);
        string Describe(Item item)
        {
            if(item==Item.Empty)return "";
            if(item==Item.Watch)return "怀表    选中后滚动滚轮调节时间，再按同一数字键收起。";
            var count=Quantity(item);
            string info=item>=Item.Reef?reefText.put:item<Item.Branch?words.kit.usage[(int)item]:item<Item.Young?reefText.stages[1]:reefText.stages[2];
            return ItemName(item)+(count>=0?" × "+count:"")+"      "+info+(Placement.Price(item)>0?"    $"+Placement.Price(item):"");
        }


        sealed class Cell
        {
            public readonly VisualElement root;
            readonly VisualElement art;
            readonly Label stack;
            readonly IslandPlay game;
            public Item item;
            int number=int.MinValue;
            public Cell(IslandPlay game,VisualElement root)
            {
                this.game=game;this.root=root;
                art=root.Q(className:"toolArt");
                stack=root.Q<Label>(className:"stack");
                art.generateVisualContent+=ctx=>game.DrawStack(ctx,item);
            }
            public void Display(Item value,bool selected)
            {
                root.EnableInClassList("held",selected);
                int count=game.Quantity(value);
                if(value==item&&count==number)return;
                item=value;number=count;
                stack.text=count<0?"":count.ToString();
                art.style.opacity=count==0?.38f:1;
                game.SetStackImage(art,item);
                root.tooltip=item==Item.Empty?"":game.ItemName(item);
                art.MarkDirtyRepaint();
            }
        }

        static readonly Color32[] pigmentDots={new(231,121,113,255),new(158,114,196,255),
            new(237,175,51,255),new(48,177,149,255)};
        void DrawStack(MeshGenerationContext ctx,Item item)
        {
            if(item==Item.Empty||item==Item.Watch||item==Item.Seed||item==Item.Coconut)return;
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
                    pen.fillColor=pigmentDots[i];pen.Fill();
                    pen.lineWidth=.9f;pen.strokeColor=new Color32(56,64,61,210);pen.Stroke();
                    x+=radius*2.5f;
                }
                return;
            }
            if(item==Item.Fish){DrawFish(ctx);return;}
            if(item==Item.Shell){DrawShell(ctx);return;}
            if(item<Item.Branch)
            {
                DrawItem(ctx,item switch{Item.Rod=>"rod",Item.Can=>"water",Item.Brush=>"brush",
                    Item.Rack=>"fish",Item.Rock=>"can",_=>"tongs"});
                return;
            }
        }

        void SetStackImage(VisualElement art,Item item)
        {
            art.EnableInClassList("pocketIcon",item==Item.Watch);
            art.style.backgroundImage=item==Item.Watch?StyleKeyword.Null:StyleKeyword.None;
            art.style.unityBackgroundImageTintColor=Color.white;
            if(item==Item.Seed||item==Item.Coconut)
                art.style.backgroundImage=designs[item==Item.Seed?6:8].icon;
            else if(item>=Item.Reef&&item<Item.End)
                art.style.backgroundImage=new StyleBackground(ReefStack.Icon(item)??coralIcons[48+ReefStack.Shape(item)]);
            else if(item>=Item.Branch&&item<Item.Reef)
                art.style.backgroundImage=new StyleBackground(coralIcons[(int)item-(int)Item.Branch]);
        }

        void SetupBag()
        {
            data.hotbar??=new Hotbar();
            // Keep the addresses of old form-only stacks, choosing the former top specimen.
            if(!Belt.paletteKeys)
            {
                void Upgrade(Item[] slots)
                {
                    if(slots==null)return;
                    for(int i=0;i<slots.Length;i++)
                    {
                        if(slots[i]<Item.Reef||slots[i]>=Item.Reef+ReefStack.Forms)continue;
                        var previous=Garden.stored.FindLast(r=>(int)r.form==ReefStack.Shape(slots[i]));
                        if(previous!=null)slots[i]=ReefStack.Key(previous);
                    }
                }
                Upgrade(Belt.slots);Upgrade(Belt.pack);Belt.paletteKeys=true;
            }
            Belt.Sync(Quantity);
            pack=ui.Q("pack");dragArt=ui.Q("dragArt");
            dragArt.generateVisualContent+=ctx=>DrawStack(ctx,pressed);
            Label("packTitle",words.kit.title);
            Bind("sellCatch",SellCatch);
            Bind("packClose",CloseBag);
            Bind("prevPage",()=>TurnPage(-1));Bind("nextPage",()=>TurnPage(1));
            for(int i=0;i<Hotbar.Size;i++)
            {
                int index=i;
                quick[i]=new Cell(this,ui.Q("slot"+i));
                Bind("slot"+i,()=>SelectItem(index));
                bindings[i]=BindCell("bindings",i);
            }
            for(int i=0;i<PageSize;i++)storage[i]=BindCell("storage",Hotbar.Size+i);
            pack.RegisterCallback<PointerMoveEvent>(e=>{
                if(pressed==Item.Empty||Vector2.Distance(pressPosition,e.position)<5)return;
                dragArt.style.left=e.localPosition.x-18;dragArt.style.top=e.localPosition.y-15;
                Show("dragArt",true);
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
            RefreshBelt();
        }
        int Address(int slot)=>slot<Hotbar.Size?slot:slot+bagPage*PageSize;
        int DropAddress(Vector2 position)
        {
            for(int i=0;i<bindings.Length;i++)
                if(bindings[i].root.worldBound.Contains(position))return i;
            for(int i=0;i<storage.Length;i++)
                if(storage[i].root.worldBound.Contains(position))return Address(Hotbar.Size+i);
            return -1;
        }
        Cell BindCell(string parent,int slot)
        {
            var root=ui.Q(parent)[slot<Hotbar.Size?slot:slot-Hotbar.Size];
            var cell=new Cell(this,root);
            root.RegisterCallback<PointerEnterEvent>(_=>{
                hover=Address(slot);Label("itemDetail",Describe(cell.item!=Item.Empty?cell.item:chosen));
            });
            root.RegisterCallback<PointerLeaveEvent>(_=>{hover=-1;Label("itemDetail",Describe(chosen));});
            root.RegisterCallback<PointerDownEvent>(e=>{
                if(Leading)return;
                int address=Address(slot);
                if(e.button==1)
                {
                    if(slot<Hotbar.Size&&cell.item!=Item.Empty)
                    {
                        int empty=Array.IndexOf(Belt.pack,Item.Empty,bagPage*PageSize,PageSize);
                        if(empty<0)empty=Array.IndexOf(Belt.pack,Item.Empty);
                        if(empty>=0){source=slot;bagPage=empty/PageSize;Assign(Hotbar.Size+empty);}
                    }
                    else ClearSelection();
                    return;
                }
                if(e.button!=0)return;
                if(source>=0){Assign(address);return;}
                if(cell.item==Item.Empty)return;
                source=address;pressed=cell.item;pressPosition=e.position;
                SetStackImage(dragArt,pressed);
                dragArt.MarkDirtyRepaint();
                UpdatePack();
            });
            return cell;
        }
        void CancelDrag(){pressed=Item.Empty;Show("dragArt",false);}
        internal void RefreshBelt()
        {
            for(int i=0;i<quick.Length;i++)quick[i].Display(Belt.slots[i],i==Belt.active);
        }
        void SelectItem(int slot)
        {
            if(modal||building)return;
            
            if(slot==Belt.active)slot=-1;
            Belt.active=slot;RefreshBelt();RefreshHand();
        }
        void ClearSelection()
        {
            source=-1;
            CancelDrag();
            UpdatePack();
        }
        void Assign(int destination)
        {
            var before=held;
            bool moved=Belt.Move(source,destination);
            if(before!=held){RefreshHand();}
            ClearSelection();
            if(!moved)return;
            RefreshBelt();Save();
        }
        internal void OpenBag(Item focus=Item.Empty)
        {
            if(modal||building)return;
            HideMarinePreview();
            modal=bagOpen=true;SyncPointer();Show("pack",true);Show("foot",false);
            Show("act",false);Show("reticle",false);
            Belt.Sync(Quantity);
            hover=source=-1;
            if(focus!=Item.Empty)
            {
                int index=Array.IndexOf(Belt.pack,focus);
                if(index>=0){bagPage=index/PageSize;source=Hotbar.Size+index;}
                else source=Array.IndexOf(Belt.slots,focus);
            }
            UpdatePack();
        }
        void CloseBag()
        {
            CancelDrag();modal=bagOpen=false;Show("pack",false);Show("foot",true);SyncPointer();
        }
        int Pages=>Belt.VisiblePages;
        void TurnPage(int step)
        {
            bagPage=Mathf.Clamp(bagPage+step,0,Pages-1);hover=-1;UpdatePack();
        }
        void UpdatePack()
        {
            bagPage=Mathf.Clamp(bagPage,0,Pages-1);
            Show("sellCatch",data.Sale>0);
            if(data.Sale>0)Label("sellCatch",string.Format(words.desk.sell,data.Sale.ToString("N0")));
            Label("itemDetail",Describe(chosen));
            Label("pageNum",(bagPage+1)+" / "+Pages);
            Show("prevPage",Pages>1);Show("nextPage",Pages>1);Show("pageNum",Pages>1);
            ui.Q("prevPage").SetEnabled(bagPage>0);ui.Q("nextPage").SetEnabled(bagPage<Pages-1);
            for(int i=0;i<PageSize;i++)
            {
                int n=bagPage*PageSize+i;
                var item=Belt.pack[n];
                storage[i].Display(item,false);
                storage[i].root.EnableInClassList("chosen",item!=Item.Empty&&item==chosen);
            }
            for(int i=0;i<bindings.Length;i++)
            {
                bindings[i].Display(Belt.slots[i],i==Belt.active);
                bindings[i].root.EnableInClassList("chosen",source==i);
            }
        }
        internal void BagKeys(in PlayerInputFrame input)
        {
            if(input.Cancel||input.Inventory){CloseBag();return;}
            int slot=input.Slot;
            if(slot<0)return;
            if(source<0&&hover>=0)
            {
                if(Belt.At(hover)==Item.Empty){source=slot;Assign(hover);return;}
                source=hover;
            }
            if(source>=0)Assign(slot);
        }
        internal void ToolInput(in PlayerInputFrame input)
        {
            if(input.Slot>=0)SelectItem(input.Slot);
            else if(Looking && input.Scroll!=0 && !input.ControlHeld && !ChoosingInteraction)
                SelectItem(Belt.active<0?(input.Scroll>0?Hotbar.Size-1:0):(Belt.active+Hotbar.Size+(input.Scroll>0?-1:1))%Hotbar.Size);
        }
    }
}
