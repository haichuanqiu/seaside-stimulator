using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    // Reconcile only committed scene fixtures. Editing, undo and previews never spend stock.
    internal sealed class GardenStock
    {
        readonly IslandPlay game;
        Island data=>game.data;
        ReefGarden reef=>data.reef;
        const string Prefix="crop/";
        internal GardenStock(IslandPlay game)=>this.game=game;
        float Ground(Vector3 p)=>game.ShoreWorldFeature.Ground(p);
        static bool Crop(Plot p)=>p.Plant && p.id!=null && p.id.StartsWith(Prefix,StringComparison.Ordinal);
        static Kind Plant(Item item)=>item==Item.Seed?Kind.Flower:Kind.Palm;

        internal int Capacity(Item item)
        {
            if(data==null)return 0;
            if(data.creative || item is Item.Rack or Item.Rock)return int.MaxValue;
            if(item is Item.Seed or Item.Coconut)
                return (item==Item.Seed?data.seeds:data.coconuts)+data.plots.FindAll(p=>Crop(p)&&p.kind==Plant(item)).Count;
            int count=0;
            foreach(var s in reef.stored)if(ReefStack.Key(s)==item)count++;
            foreach(var s in reef.sites)if(s.fixtureStock==(int)item)count++;
            return count;
        }

        internal bool Suitable(Item item,ref Vector3 p)
        {
            p.y=Ground(p);
            if(item is Item.Seed or Item.Coconut)
            {
                if(p.y<.08f)return false;
                foreach(var tree in game.palms)if(IslandPlay.Distance(p,tree)<.7f)return false;
                return true;
            }
            var stage=item==Item.Rack?ReefStage.Nursery:item==Item.Rock?ReefStage.Base:
                ReefStack.Shape(item)>=(int)Form.Forest?ReefStage.Giant:ReefStage.Colony;
            float radius=item==Item.Rack?1.32f:.72f;
            foreach(var s in reef.sites)
                if(string.IsNullOrEmpty(s.fixture)&&s.stage!=ReefStage.Loose&&IslandPlay.Distance(p,s.pos)<radius+s.Radius)return false;
            return Seabed(p,radius,stage);
        }

        internal void Editing()
        {
            foreach(var f in game.land.parent.GetComponentsInChildren<PearlTide.Presentation.GardenFixture>())f.DisplayPreview(true);
            foreach(var p in data.plots)if(Crop(p)&&p.model)p.model.SetActive(false);
            foreach(var s in reef.sites)if(!string.IsNullOrEmpty(s.fixture)&&s.view)s.view.SetActive(false);
        }

        internal void Sync()
        {
            var fixtures=game.land.parent.GetComponentsInChildren<PearlTide.Presentation.GardenFixture>();
            var ids=new HashSet<string>();
            foreach(var f in fixtures)ids.Add(f.identity);
            var removed=data.plots.FindAll(p=>Crop(p)&&!ids.Contains(p.id.Substring(Prefix.Length)));
            foreach(var p in removed)
            {
                if(!p.harvested&&!data.creative){if(p.kind==Kind.Flower)data.seeds++;else data.coconuts++;}
                if(p.model)UnityEngine.Object.Destroy(p.model);
                data.plots.Remove(p);
            }
            if(removed.Count>0)data.facilities.Removed(removed);
            foreach(var s in reef.sites.FindAll(s=>!string.IsNullOrEmpty(s.fixture)&&!ids.Contains(s.fixture)))
            {
                reef.sites.Remove(s);
                if(s.view)UnityEngine.Object.Destroy(s.view);
                s.view=null;s.fixture=null;s.fixtureStock=0;
                if(data.creative)continue;
                if(s.Rack)foreach(var plug in s.plugs)(plug.days>=2?reef.young:reef.pieces)[plug.value]++;
                else if(s.Mature)reef.stored.Add(s);
                else foreach(int sample in s.stock)reef.young[sample]++;
            }
            foreach(var f in fixtures)
            {
                var item=(Item)f.stock;
                f.DisplayPreview(false);
                if(item is Item.Seed or Item.Coconut)BindPlant(f,item);
                else BindReef(f,item);
            }
            if(game.Ready)
            {
                game.GridFeature.RefreshRocks();
                game.RefreshBelt();
            }
        }

        void BindPlant(PearlTide.Presentation.GardenFixture f,Item item)
        {
            var id=Prefix+f.identity;
            var p=data.plots.Find(x=>x.id==id);
            if(p==null)
            {
                p=new Plot{id=id,kind=Plant(item),position=f.transform.position};
                if(!data.creative){if(item==Item.Seed)data.seeds=Mathf.Max(0,data.seeds-1);else data.coconuts=Mathf.Max(0,data.coconuts-1);}
                if(item==Item.Seed)data.season.flower=true;
                data.plots.Add(p);
                data.facilities.Placed(p);
            }
            p.position=f.transform.position;p.yaw=f.transform.eulerAngles.y;
            if(!p.model)p.model=game.ShoreWorldFeature.Make(p);
            p.model.transform.SetPositionAndRotation(p.position,p.Rotation);
            p.model.SetActive(true);
        }

        void BindReef(PearlTide.Presentation.GardenFixture f,Item item)
        {
            var site=reef.sites.Find(s=>s.fixture==f.identity);
            if(site==null)
            {
                if(item is Item.Rack or Item.Rock)
                    site=reef.Add(item==Item.Rack?ReefStage.Nursery:ReefStage.Base,f.transform.position,reef.dawn);
                else
                {
                    site=reef.stored.Find(s=>ReefStack.Key(s)==item);
                    if(site!=null){reef.stored.Remove(site);reef.sites.Add(site);}
                    else
                    {
                        var form=(Form)ReefStack.Shape(item);
                        site=reef.Add(form>=Form.Forest?ReefStage.Giant:ReefStage.Colony,f.transform.position,reef.dawn);
                        site.age=3;site.form=form;site.seed=1;
                        for(int i=0;i<4;i++)if((ReefStack.Colors(item)&(1<<i))!=0)site.stock.Add(i);
                    }
                }
                site.fixture=f.identity;site.fixtureStock=f.stock;
            }
            site.pos=f.transform.position;site.yaw=f.transform.eulerAngles.y;
            if(!site.view)game.DrawReef(site);
            site.view.transform.SetPositionAndRotation(site.pos,f.transform.rotation);
            site.view.SetActive(true);
        }

        internal Vector3 Half(Plot p)
        {
            var d=game.designs[(int)p.kind];
            return new Vector3(d.width,p.Structure?2.3f:.8f,d.depth);
        }
        internal bool Contains(Plot p,Vector3 point,float extra=.02f)
        {
            var v=p.Local(point);var h=Half(p);
            return Mathf.Abs(v.x)<h.x+extra&&Mathf.Abs(v.z)<h.z+extra;
        }
        internal bool Seabed(Vector3 p,float radius,ReefStage stage=ReefStage.Loose,bool checkPier=true)
        {
            float y=Ground(p);
            float depth=stage switch
            {
                ReefStage.Giant=>5.5f,
                ReefStage.Colony or ReefStage.Base=>3.05f,
                _=>1.32f
            };
            if(y> -depth||y< -14)return false;
            if(checkPier)foreach(var plot in data.plots)
                if(plot.Structure&&Contains(plot,p,radius))return false;
            for(int i=0;i<8;i++)
            {
                float h=Ground(p+Quaternion.Euler(0,i*45,0)*Vector3.forward*radius);
                if(h>-.95f||Mathf.Abs(h-y)>Mathf.Max(.65f,radius*.35f))return false;
            }
            return true;
        }
    }
}
