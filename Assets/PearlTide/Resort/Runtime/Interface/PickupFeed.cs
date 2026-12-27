using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ShorePickupFeedController
    {
        readonly IslandPlay _owner;
        internal ShorePickupFeedController(IslandPlay _owner) => this._owner = _owner;

        internal void BindFeed()
        {
            var stack=_owner.ui.Q("pickups");
            _owner.feed=new IslandPlay.Pickup[stack.childCount+1];
            for(int i=0;i<_owner.feed.Length;i++)
            {
                var row=i==0?_owner.ui.Q("echoGain"):stack[i-1];
                _owner.feed[i]=new IslandPlay.Pickup{row=row,icon=row[0],caption=(Label)row[1],amount=(Label)row[2]};
                row.style.display=DisplayStyle.None;
            }
        }

        internal void ShowGain(IslandPlay.Gain kind,int count,Item coral)
        {
            if(count<=0)return;
            float now=Time.unscaledTime;
            IslandPlay.Pickup slot=null;
            foreach(var item in _owner.feed)
            {
                if((kind==IslandPlay.Gain.Echo)!=(item==_owner.feed[0]))continue;
                if(item.count>0 && item.kind==kind && item.coral==coral && now-item.received<IslandPlay.Hold+IslandPlay.Fade)
                {
                    item.count+=count;
                    item.amount.text="+"+item.count.ToString("N0");
                    item.received=now;
                    item.row.style.opacity=1;
                    return;
                }
                if(slot==null || item.count==0 || (slot.count!=0&&item.received<slot.received))slot=item;
            }
            slot.kind=kind;
            slot.coral=coral;
            slot.count=count;
            slot.received=now;
            slot.row.BringToFront();
            slot.row.style.display=DisplayStyle.Flex;
            slot.row.style.opacity=1;
            slot.caption.text=kind==IslandPlay.Gain.Coral?_owner.BackpackFeature.ItemName(coral):_owner.words.gains[(int)kind];
            slot.amount.text="+"+count.ToString("N0");
            var art=slot.icon;
            art.generateVisualContent-=IslandPlay.DrawFish;
            art.generateVisualContent-=IslandPlay.DrawShell;
            art.generateVisualContent-=IslandPlay.DrawEcho;
            art.generateVisualContent-=IslandPlay.DrawConch;
            art.generateVisualContent-=IslandPlay.DrawUniversal;
            art.style.backgroundImage=StyleKeyword.None;
            art.style.unityBackgroundImageTintColor=Color.white;
            switch(kind)
            {
                case IslandPlay.Gain.Coral:_owner.BackpackFeature.SetStackImage(art,coral);break;
                case IslandPlay.Gain.Shell:art.generateVisualContent+=IslandPlay.DrawShell;break;
                case IslandPlay.Gain.Fish:art.generateVisualContent+=IslandPlay.DrawFish;break;
                case IslandPlay.Gain.Seed:art.style.backgroundImage=_owner.designs[6].icon;break;
                case IslandPlay.Gain.Coconut:art.style.backgroundImage=_owner.designs[8].icon;break;
                case IslandPlay.Gain.Money:art.style.backgroundImage=_owner.icons[3];art.style.unityBackgroundImageTintColor=new Color(.76f,.46f,.09f);break;
                case IslandPlay.Gain.Echo:art.generateVisualContent+=IslandPlay.DrawEcho;break;
                case IslandPlay.Gain.Conch:art.generateVisualContent+=IslandPlay.DrawConch;break;
                case IslandPlay.Gain.Universal:art.generateVisualContent+=IslandPlay.DrawUniversal;break;
            }
            art.MarkDirtyRepaint();
        }
    }
}
