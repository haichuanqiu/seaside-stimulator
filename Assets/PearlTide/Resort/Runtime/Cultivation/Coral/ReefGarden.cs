using System;
using System.Collections.Generic;
using UnityEngine;

namespace PearlResort
{
    public enum ReefStage { Loose, Nursery, Base, Colony, Giant }

    [Serializable] public sealed class Plug
    {
        public int cell,value,days,cleaned;
        [NonSerialized] public MeshRenderer surface;
        [NonSerialized] public MeshCollider picking;
        [NonSerialized] public AlgaePatch patch;
        public Bounds Bounds=>surface.bounds;
        public bool Dirty(int day)=>days<2 && cleaned<day;
    }
    [Serializable] public sealed class Reef
    {
        public ReefStage stage;
        public Form form;
        public int id,seed,cleaned,age,parents,supportId;
        public string fixture;
        public int fixtureStock;
        public float yaw;
        public Vector3 pos;
        // Value = species * 4 + pigment. Sorted only for recipes, not for layout.
        public List<int> stock=new();
        public List<Plug> plugs=new();
        public bool Rack=>stage==ReefStage.Nursery;
        public const int RackSize=8;
        public int Capacity=>Rack?RackSize:4;
        // Plugs represent individual growth slots or small cleaning sites on one colony.
        public int PartCount=>stage==ReefStage.Base?stock.Count:GiantCrown?4:3;
        public int CleanCount(int day)
        {
            int total=0;
            foreach(var p in plugs)if(!p.Dirty(day))total++;
            return total;
        }
        public void PrepareSlots()
        {
            if(stage==ReefStage.Loose||Rack)return;
            if(plugs.Count!=PartCount)
            {
                plugs.Clear();
                for(int i=0;i<PartCount;i++)plugs.Add(new Plug{cell=i,cleaned=cleaned});
            }
        }
        public int Count=>Rack?plugs.Count:stock.Count;
        [NonSerialized] public GameObject view;
        public bool Mature=>stage==ReefStage.Colony || stage==ReefStage.Giant&&age>=3 || Rack&&plugs.Exists(p=>p.days==2);
        public bool Dirty(int day)=>Rack ? plugs.Exists(p=>p.Dirty(day)) : cleaned<day && (stage==ReefStage.Colony ||
            stage==ReefStage.Base&&stock.Count==4 || stage==ReefStage.Giant ||
            stage==ReefStage.Nursery&&stock.Count>0&&!Mature);
        // Only the attachment point excludes neighbours. Crowns can overlap on adjacent cells.
        public const float ColonyRadius=.72f,GiantRadius=.92f;
        public bool GiantCrown=>stage==ReefStage.Giant ||
            stage==ReefStage.Colony && (form is Form.Table or Form.Brain or Form.Leaf);
        public float Radius=>stage switch{ReefStage.Loose=>.25f,ReefStage.Nursery=>1.32f,
            _=>GiantCrown?GiantRadius:ColonyRadius};
        public float Height=>stage switch
        {
            ReefStage.Loose=>.2f, ReefStage.Nursery=>1.12f, ReefStage.Base=>1.05f,
            _=>ColonyLayout.Height(this)*Growth
        };
        public float Growth=>stage==ReefStage.Giant?Mathf.Lerp(.18f,1,Mathf.Clamp01(age/3f)):1;
        public float AimRadius=>stage is ReefStage.Colony or ReefStage.Giant
            ? ColonyLayout.Reach(this)*Growth : stage==ReefStage.Base?.88f:Radius;
    }

    [Serializable] public sealed class ReefGarden
    {
        [NonSerialized] public bool unlimited;
        public List<Reef> sites=new();
        public List<Reef> stored=new();
        public int[] pieces=new int[24], young=new int[24];
        [NonSerialized] public List<int> discoveries=new();
        public static int RecipeId(List<int> stock)
        {
            int key=0;
            foreach(int value in stock)key+=1<<(3*(value/4));
            return key;
        }
        public static int PairId(Form a,Form b)=>300000+Math.Min((int)a,(int)b)*16+Math.Max((int)a,(int)b);
        public bool Known(int recipe,Form form)=>discoveries!=null&&discoveries.Contains(recipe*16+(int)form);
        [field: NonSerialized] public event Action<int> Discovered;
        void Discover(int recipe,Form form)
        {
            if(Known(recipe,form))return;
            int key=recipe*16+(int)form;
            discoveries.Add(key);
            Discovered?.Invoke(key);
        }
        public bool planted;
        public int serial,lastSpawn,trialDay,dawn;
        public List<string> trials=new();
        public Reef Add(ReefStage stage,Vector3 point,int day)
        {
            var r=new Reef{stage=stage,id=++serial,seed=UnityEngine.Random.Range(1,100000000),pos=point,cleaned=day};
            sites.Add(r);return r;
        }
        public bool Insert(Reef r,int value,int day)
        {
            if(value<0||value>=24||r.age>0)return false;
            if(r.Rack)
            {
                if((!unlimited && pieces[value]<=0) || r.Count>=r.Capacity)return false;
                for(int cell=0;cell<r.Capacity;cell++)
                    if(PlantAt(r,cell,value,day))return true;
                return false;
            }

            if(r.stage!=ReefStage.Base || r.stock.Count>=4)return false;
            int[] bag=young;
            if(!unlimited && bag[value]<1)return false;
            planted = true;
            if(!unlimited)bag[value]--;
            r.stock.Add(value);r.cleaned=day;
            r.PrepareSlots();
            return true;
        }
        public bool PlantAt(Reef rack,int cell,int value,int day)
        {
            if(!rack.Rack||cell<0||cell>=rack.Capacity||value<0||value>=pieces.Length||
               (!unlimited && pieces[value]<=0)||rack.plugs.Exists(p=>p.cell==cell))return false;
            rack.plugs.Add(new Plug{cell=cell,value=value,cleaned=day});
            planted = true;
            if(!unlimited)pieces[value]--;
            return true;
        }
        public bool Harvest(Reef r,Plug p)
        {
            if(!sites.Contains(r)||!r.Rack||p==null||p.days<2||!r.plugs.Remove(p))return false;
            young[p.value]++;
            r.PrepareSlots();
            return true;
        }
        public bool Obscured(Ray ray,float distance)
        {
            if(distance<=0)return false;
            foreach(var r in sites)
            {
                if(r.plugs.Count==0)continue;
                var mesh=r.plugs[0].picking;
                if(mesh&&mesh.Raycast(ray,out _,distance))return true;
            }
            return false;
        }
        public bool Supporting(Reef reef)=>reef.id!=0&&sites.Exists(x=>x.supportId==reef.id);
        public bool Store(Reef r)
        {
            if(r.Rack||!r.Mature||Supporting(r)||!sites.Remove(r))return false;
            r.supportId=0;stored.Add(r);
            return true;
        }
        public static Form Recipe(List<int> input,int roll)
        {
            if(input.Count!=4)return Form.Mixed;
            int[] n=new int[6];
            foreach(int v in input)n[v/4]++;
            for(int i=0;i<6;i++)if(n[i]==4&&roll<50)return (Form)(i+1);
            if(roll<25){
                if(n[1]==2&&n[3]==2)return Form.Terrace;
                if(n[4]==2&&n[3]==2)return Form.Bouquet;
                if(n[0]==2&&n[5]==2)return Form.Crown;
            }
            return Form.Mixed;
        }
        public static int Pair(Form a,Form b,out Form child)
        {
            if(a>b)(a,b)=(b,a);
            if(a==Form.Stag&&b==Form.Crown){child=Form.Forest;return 20;}
            if(a==Form.Table&&b==Form.Terrace){child=Form.Layers;return 20;}
            if(a==Form.Leaf&&b==Form.Bouquet){child=Form.Rose;return 15;}
            child=Form.Mass;
            return a==Form.Mixed&&b==Form.Mixed?30:0;
        }
        public bool Clean(Reef r,int day,Plug selected)
        {
            if(!r.Dirty(day)||selected==null||!r.plugs.Contains(selected)||!selected.Dirty(day))return false;
            selected.cleaned=day;
            if(r.Rack)
            {
                selected.days++;
                return true;
            }
            if(r.plugs.Exists(p=>p.Dirty(day)))return true;
            r.cleaned=day;
            if(r.stage==ReefStage.Base||r.stage==ReefStage.Giant&&r.age<3)r.age++;
            if(r.stage==ReefStage.Base&&r.stock.Count==4&&r.age>=2)
            {
                r.form=Recipe(r.stock,new System.Random(r.seed).Next(100));
                Discover(RecipeId(r.stock),r.form);
                r.stage=ReefStage.Colony;
                r.PrepareSlots();
            }
            if(r.stage==ReefStage.Giant&&r.age==3&&r.parents!=0)Discover(r.parents,r.form);
            return true;
        }
        // Narrow vertical cores preserve dense planting without blocking a whole XZ column.
        public bool Clear(Vector3 point,float radius,Reef exclude=null,float height=.2f)
        {
            foreach(var r in sites)
            {
                if(r==exclude)continue;
                float dx=point.x-r.pos.x,dz=point.z-r.pos.z,extent=radius+r.Radius+.08f;
                if(dx*dx+dz*dz>=extent*extent)continue;
                if(point.y+height+.03f>r.pos.y && r.pos.y+r.Height+.03f>point.y)return false;
            }
            return true;
        }
        public int Sunrise(int day,Func<Vector3,float,bool> seabed,Func<Vector3,Vector3> floor=null)
        {
            if(day<=dawn)return 0;
            dawn=day;
            int born=0;
            for(int i=sites.Count-1;i>=0;i--)born+=Breed(sites[i],day-1,seabed,floor);
            return born;
        }
        int Breed(Reef parent,int day,Func<Vector3,float,bool> seabed,Func<Vector3,Vector3> floor=null)
        {
            if(parent.stage!=ReefStage.Colony||parent.cleaned!=day)return 0;
            if(day!=trialDay){trials.Clear();trialDay=day;}
            int born=0;
            for(int i=sites.Count-1;i>=0;i--)
            {
                var other=sites[i];
                if(other==parent||other.stage!=ReefStage.Colony||other.cleaned!=day||
                    Vector3.Distance(parent.pos,other.pos)>5)continue;
                int chance=Pair(parent.form,other.form,out var form);
                if(chance==0)continue;
                int a=Math.Min(parent.id,other.id),b=Math.Max(parent.id,other.id);
                string key=a+"-"+b;
                if(trials.Contains(key))continue;
                var rng=new System.Random(unchecked(a*10391+b*7919+day*17027+ (parent.seed^other.seed)));
                int roll=rng.Next(100);
                int start=rng.Next(24);
                float height=ColonyLayout.Height(form);
                for(int j=0;j<48;j++)
                {
                    var spot=(parent.pos+other.pos)*.5f+Quaternion.Euler(0,(j+start)*15,0)*Vector3.forward*(j<24?5.65f:7.5f);
                    if(floor!=null)spot=floor(spot);
                    if(!Clear(spot,Reef.GiantRadius,null,height)||!seabed(spot,Reef.GiantRadius))continue;
                    trials.Add(key);
                    if(roll<chance)
                    {
                        var baby=Add(ReefStage.Giant,spot,day+1);
                        baby.parents=PairId(parent.form,other.form);
                        baby.form=form;baby.stock.AddRange(parent.stock);baby.stock.AddRange(other.stock);born++;
                    }
                    break;
                }
            }
            return born;
        }
    }
}
