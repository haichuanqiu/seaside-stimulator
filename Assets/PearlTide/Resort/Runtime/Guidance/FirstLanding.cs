using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ShoreFirstLandingController
    {
        readonly IslandPlay _owner;
        internal ShoreFirstLandingController(IslandPlay _owner) => this._owner = _owner;

        Plot beachGoal;
        internal void FamilyCall()
        {
            _owner.ShoreUIFeature.BeginModal();
            _owner.familyCall=true;
            _owner.data.familyRead=true;
            var shade=_owner.ui.Q("shade");
            shade.AddToClassList("talking");
            shade.AddToClassList("family");
            _owner.ShoreUIFeature.Show("shade",true);
            _owner.ShoreUIFeature.Show("content",false);
            _owner.ShoreUIFeature.Show("speech",true);
            _owner.ShoreUIFeature.Show("familyArt",true);
            var art=_owner.ui.Q("familyArt");
            art.generateVisualContent-=IslandPlay.DrawShell;
            art.style.backgroundImage=_owner.designs[(int)Kind.Home].icon;
            _owner.ShoreUIFeature.Label("heading","爸   ·   家庭群");
            _owner.ShoreUIFeature.Label("close","稍后再聊");
            _owner.ShoreUIFeature.Label("speech",$"你说要自己开度假村，岛给你买了，{_owner.data.money:N0} 金币也打过去了。\n要是连一位客人都招待不好，就回来继承那几百万家产。");
            _owner.ShoreUIFeature.Offer("我才不回去。",FamilyReply);
        }

        void FamilyReply()
        {
            var art=_owner.ui.Q("familyArt");
            art.style.backgroundImage=StyleKeyword.None;
            art.generateVisualContent+=IslandPlay.DrawShell;
            art.MarkDirtyRepaint();
            _owner.ShoreUIFeature.Label("heading","妈   ·   家庭群");
            bool collect=ClosestShell(false)!=null;
            _owner.ShoreUIFeature.Label("speech",collect ?
                "别理你爸。还记得你小时候，非要把整片沙滩装进行李箱吗？\n先替妈捡一枚贝壳吧。等码头修好，我就坐船去看你。" :
                "别理你爸。先在岸边修个码头吧。总不能让第一位客人游过来，对不对？");
            _owner.ShoreUIFeature.Offer(collect?"给你挑枚漂亮的。":"我去看看海岸。",()=>{
                _owner.data.shellErrand=collect;
                _owner.Close();
            });
        }

        Plot ClosestShell(bool conch)
        {
            Plot result=null;
            float best=float.MaxValue;
            foreach(var item in _owner.data.plots)
            {
                if(item.kind!=Kind.Shell || (item.conch>0)!=conch)continue;
                float d=IslandPlay.Distance(_owner.actor.position,item.position);
                if(d<best){result=item;best=d;}
            }
            return result;
        }

        internal void MarkBeachGoal()
        {
            if(beachGoal!=null)_owner.IslandGuideFeature.MarkTarget(beachGoal.position+Vector3.up*.42f,beachGoal.conch>0?"海螺":"贝壳");
        }

        string EquipHint(Item item,string label)
        {
            int slot=System.Array.IndexOf(_owner.Belt.slots,item);
            if(slot<0)return (IslandPlay.TouchMode?"背包":"E 打开背包")+"，把"+label+"放到快捷栏";
            return IslandPlay.TouchMode?$"点快捷栏第 {slot+1} 格，拿出{label}":$"按 {slot+1} 拿出{label}";
        }

        internal void OpeningHint()
        {
            void Hint(string title,string detail)
            {
                _owner.ShoreUIFeature.Show("pinnedTask",true);
                _owner.ShoreUIFeature.Label("pinnedTitle",title);
                _owner.ShoreUIFeature.Label("pinnedSteps",detail);
            }
            beachGoal=null;
            var island=_owner.data;
            var q=island.opening;
            bool touch=IslandPlay.TouchMode;
            string menu=touch?"菜单":"Esc 菜单";
            if(island.shellErrand && !q.Completed && !_owner.diving)
            {
                beachGoal=ClosestShell(false);
                if(beachGoal!=null)
                {
                    bool near=IslandPlay.Distance(_owner.actor.position,beachGoal.position)<2.25f;
                    Hint("给妈妈的贝壳",near?(touch?"点「拾取」":"按 F 拾取贝壳"):
                        (touch?"用摇杆走向贝壳标记":"用 WASD 走向贝壳标记，鼠标转向"));
                    return;
                }
            }
            if(q.Status==OpeningQuest.Stage.Offered)
            {
                Hint("新岛开业",menu+" → 任务 → 接取任务");
                return;
            }
            int done=0;
            Kind? missing=null;
            foreach(var part in OpeningQuest.RequiredBuildings)
                if(island.facilities.Ready(part))done++;
                else missing??=part;
            if(missing is Kind kind)
            {
                string catalog=kind==Kind.Room?"房子 → 水屋":"房子 → 其它";
                string build=touch?"点建造":"按 B 建造";
                string tip=kind switch
                {
                    Kind.Pier=>build+" → 大厅出口铺栈道上岸，入口铺栈道接码头",
                    Kind.Room=>build+" → "+catalog+"，客房位置由你选",
                    _=>build+" → "+catalog
                };
                Hint($"建造{OpeningQuest.Label(kind)}    {done} / 3",_owner.diving?"先游回岸上":tip);
                return;
            }
            if(!q.Completed)
            {
                Hint("开业验收    3 / 3",menu+" → 任务 → 确认完成");
                return;
            }
            if(!IslandUpgrade.Flower(island))
            {
                Hint("种下一株花苗",_owner.diving?"先游回岸上":_owner.held==Item.Seed?
                    "点「种下」进入建造，选干沙地放置":"建造 → 植物 → 培育 → 花苗");
                return;
            }
            if(!IslandUpgrade.Coral(island))
            {
                string tip;
                if(!System.Array.Exists(island.reef.pieces,n=>n>0))tip=menu+" → 海岛 → 领取珊瑚苗";
                else if(!island.reef.sites.Exists(r=>r.Rack))tip="建造 → 漂浮 → 培育 → 珊瑚育苗架";
                else if(!_owner.diving)tip="游到育苗架附近";
                else if(!_owner.submerged)tip=touch?"点「潜水」":"按 V 下潜";
                else if(_owner.target is { Rack:true } && !_owner.PlacingUnderwater)
                    tip=touch?"打开育苗架，点空位选珊瑚苗":"左键打开育苗架，点空位选珊瑚苗";
                
                else tip="空手对准海底的育苗架";
                Hint("种下第一株珊瑚",tip);
                return;
            }
            Hint("准备迎客",menu+" → 海岛 → 升至 2 级");
        }
    }
}
