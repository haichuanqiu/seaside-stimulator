using System;

namespace PearlResort
{
    // Stable save IDs. Each coral range holds six shapes in four colours.
    public enum Item { Empty, Brush, Rod, Can, Tongs, Rack, Rock, Shell, Fish, Seed, Coconut, Watch, Branch=12, Young=36, Reef=60, End=60+15*ReefStack.Forms }

    [Serializable]
    public sealed class Hotbar
    {
        public const int Size=9;
        public Item[] slots=new Item[Size]{Item.Rack,Item.Brush,Item.Rod,Item.Tongs,Item.Can,Item.Seed,Item.Coconut,Item.Rock,Item.Watch};
        public const int PageSize=27;
        public const int Pages=((int)Item.End+PageSize-1)/PageSize;
        public Item[] pack=new Item[PageSize*Pages];
        public bool paletteKeys;
        public int active;

        // Addresses 0..8 are the original save's quick slots. All other addresses
        // belong to the backpack. Counts remain in Island and ReefGarden.
        public Item At(int address)=>address<Size?slots[address]:pack[address-Size];
        void Set(int address,Item item)
        {
            if(address<Size)slots[address]=item;
            else pack[address-Size]=item;
        }

        // Existing stacks keep their address, including items deliberately moved into the bag.
        public void Receive(Item item)
        {
            if(item==Item.Empty||Array.IndexOf(slots,item)>=0||Array.IndexOf(pack,item)>=0)return;
            int free=Array.IndexOf(slots,Item.Empty);
            if(free>=0)slots[free]=item;
            else
            {
                free=Array.IndexOf(pack,Item.Empty);
                if(free>=0)pack[free]=item;
            }
        }
        public int VisiblePages
        {
            get
            {
                int last=Array.FindLastIndex(pack,item=>item!=Item.Empty);
                return Math.Min(Pages,Math.Max(3,(last+1)/PageSize+1));
            }
        }
        public void Sync(Func<Item,int> quantity)
        {
            if(slots==null||slots.Length!=Size)Array.Resize(ref slots,Size);
            if(pack==null||pack.Length!=PageSize*Pages)Array.Resize(ref pack,PageSize*Pages);
            if(active< -1||active>=Size)active=0;
            // Visit quick slots first so a legacy binding wins over any duplicate.
            var seen=new bool[(int)Item.End];
            for(int i=0;i<Size+pack.Length;i++)
            {
                var item=At(i);
                if(item==Item.Empty)continue;
                if(item<Item.Empty||item>=Item.End||seen[(int)item]||quantity(item)==0)
                    Set(i,Item.Empty);
                else seen[(int)item]=true;
            }
            int next=0;
            for(Item item=Item.Brush;item<Item.End;item++)
            {
                if(seen[(int)item]||quantity(item)==0)continue;
                while(next<pack.Length&&pack[next]!=Item.Empty)next++;
                if(next==pack.Length)break;
                pack[next++]=item;
            }
        }
        public bool Move(int source,int destination)
        {
            int length=Size+pack.Length;
            if(source<0||destination<0||source>=length||destination>=length||source==destination)return false;
            Item item=At(source);
            if(item==Item.Empty)return false;
            Set(source,At(destination));
            Set(destination,item);
            return true;
        }
    }
}
