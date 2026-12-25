using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    public partial class IslandPlay
    {
        bool familyCall;
        bool StartingBeach=>System.IO.Path.GetFileNameWithoutExtension(savePath)=="crescent";
        Plot beachGoal;
        void FamilyCall()
        {
            BeginModal();
            familyCall=true;
            data.familyRead=true;
            var shade=ui.Q("shade");
            shade.AddToClassList("talking");
            shade.AddToClassList("family");
            Show("shade",true);
            Show("content",false);
            Show("speech",true);
            Show("familyArt",true);
            var art=ui.Q("familyArt");
            art.generateVisualContent-=DrawShell;
            art.style.backgroundImage=designs[(int)Kind.Home].icon;
            Label("heading","爸   ·   家庭群");
            Label("close","稍后再聊");
            Label("speech",$"你说要自己开度假村，岛给你买了，{data.money:N0} 金币也打过去了。\n要是连一位客人都招待不好，就回来继承那几百万家产。");
            Offer("我才不回去。    G",FamilyReply);
        }

        internal void AnswerFamily()
        {
            if(familyCall)confirm?.Invoke();
        }

        void FamilyReply()
        {
            var art=ui.Q("familyArt");
            art.style.backgroundImage=StyleKeyword.None;
            art.generateVisualContent+=DrawShell;
            art.MarkDirtyRepaint();
            Label("heading","妈   ·   家庭群");
            bool collect=ClosestShell(false)!=null;
            Label("speech",collect ?
                "别理你爸。还记得你小时候，非要把整片沙滩装进行李箱吗？\n先替妈捡一枚贝壳吧。等码头修好，我就坐船去看你。" :
                "别理你爸。先在岸边修个码头吧。总不能让第一位客人游过来，对不对？");
            Offer(collect?"给你挑枚漂亮的。    G":"我去看看海岸。    G",()=>{
                data.opening.Accept();
                data.trackedQuest="opening";
                data.shellErrand=collect;
                Close();
            });
        }

        Plot ClosestShell(bool conch)
        {
            Plot result=null;
            float best=float.MaxValue;
            foreach(var item in data.plots)
            {
                if(item.kind!=Kind.Shell || (item.conch>0)!=conch)continue;
                float d=Distance(actor.position,item.position);
                if(d<best){result=item;best=d;}
            }
            return result;
        }

        void MarkBeachGoal()
        {
            var mark=ui.Q("marker");
            mark.RemoveFromClassList("souvenir");
            if(beachGoal==null || Distance(actor.position,beachGoal.position)<2.25f)return;
            var v=eye.WorldToViewportPoint(beachGoal.position+Vector3.up*.42f);
            if(v.z<0)v.x=1-v.x;
            var rect=ui.contentRect;
            if(rect.width<200 || rect.height<320)return;
            bool edge=v.z<=0 || v.x<.06f || v.x>.94f;
            mark.style.left=Mathf.Clamp((edge?(v.x<.5f?0:1):v.x)*rect.width-48,16,rect.width-155);
            mark.style.top=Mathf.Clamp((edge?.48f:1-v.y)*rect.height-30,154,rect.height-154);
            int metres=Mathf.CeilToInt(Distance(actor.position,beachGoal.position));
            Label("marker",(edge&&v.x<.5f?"◀  ":"")+(beachGoal.conch>0?"海螺":"贝壳")+"  "+metres+" m"+(edge&&v.x>=.5f?"  ▶":""));
            mark.AddToClassList("souvenir");
            Show("marker",true);
        }

        // The hint and the G action resolve the same live target, including after reload.
        void OpeningHint(bool act)
        {
            void Hint(string title,string detail)
            {
                Show("pinnedTask",true);
                Label("pinnedTitle",title);
                Label("pinnedSteps",detail);
            }
            beachGoal=null;
            if(diving){Show("pinnedTask",false);return;}
            var q=data.opening;
            if(q.Status==OpeningQuest.Stage.Offered)
            {
                if(!StartingBeach)
                {
                    Hint("新岛开业",TouchMode?"点此打开手册，接取开业委托。":"按 G  打开手册，接取开业委托。");
                    if(act)Panel(3);
                    return;
                }
                Hint("家里来消息了",TouchMode?"点此回复爸妈的消息":"按 G  回复爸妈的消息");
                if(act)FamilyCall();
                return;
            }
            bool souvenir=data.shellErrand && !q.Completed;
            if(souvenir || (q.Completed && !IslandUpgrade.Eligible(data) && data.OnBeach>0))
            {
                beachGoal=ClosestShell(!souvenir);
                if(beachGoal!=null)
                {
                    bool close=Distance(actor.position,beachGoal.position)<2.25f;
                    Hint(souvenir?"给妈妈的贝壳":"退潮后的海螺",TouchMode?
                        (close?"点击旁边的拾取提示":"点此自动走近，或用摇杆跟着标记走") :
                        close?"按 F  拾取脚边的"+(souvenir?"贝壳":"海螺"):
                        "WASD 移动，鼠标转向，跟着标记走。\n按 G  自动走近，按 F 拾取");
                    if(act&&!close)WalkTo(beachGoal.position,1.35f);
                    return;
                }
            }
            if(q.Completed)
            {
                if(IslandUpgrade.Eligible(data))
                {
                    Hint("准备迎客",TouchMode?"点此打开岛屿手册，确认升级。":"按 G  打开岛屿手册，确认升级。");
                    if(act)Panel(0);
                }
                else if(data.echoes>0 && data.echoes+data.Conches+data.journal.Available>=IslandUpgrade.Cost)
                {
                    bool home=data.Find(Kind.Home)!=null;
                    Hint("等明早的潮水",TouchMode?(home?"点此休息到明早":"靠近空客房的床休息，或点此放置自住小屋"):
                        home?"在家中床边按 F，或按 G 休息到明早。":"在空客房床边按 F 休息到明早，\n也可以按 G 放置自住小屋。");
                    if(act){if(home)Sleep();else RequestPreset(Kind.Home);}
                }
                else
                {
                    Hint($"海螺  {data.Conches} / {IslandUpgrade.Cost}    ·    回声  {data.echoes}",
                        TouchMode?"在岸边点此选鱼竿，再点抛竿。\n次日拾取海螺，升级后接客。":
                            "在岸边按 G 选鱼竿，再按 G 抛竿。\n次日拾取回声带来的海螺，升级后接客。");
                    if(act && fishing<=0){if(held==Item.Rod)Fish();else OpenBag(Item.Rod);}
                }
                return;
            }
            int done=0;
            foreach(var kind in OpeningQuest.RequiredBuildings)if(data.facilities.Ready(kind))done++;
            foreach(var kind in OpeningQuest.RequiredBuildings)
            {
                if(data.facilities.Ready(kind))continue;
                var part=data.facilities.Repair(kind);
                var design=designs[(int)part];
                string title=kind==Kind.Pier?"让船靠岸":kind==Kind.Lobby?"让客人办理入住":"给客人留一间房";
                string tip=kind==Kind.Pier?"选深水区，给船留出进出航道。":
                    kind==Kind.Lobby?"靠近码头放置，给入口留出通道。":"在大堂旁放一座带床的水上屋。";
                if(NativeStructure(part))
                {
                    Hint($"{title}    {done} / 3",$"{tip}\n{(TouchMode?"点此":"按 G ")}建造{design.label}，放好后保存。");
                    if(act)RequestPreset(part);
                    return;
                }
                bool afford=data.money>=design.cost;
                string trigger=TouchMode?"点此":"按 G ";
                Hint($"{title}    {done} / 3",afford?$"{tip}\n{trigger}摆放{design.label}   ·   {design.cost:N0} 金币":
                    data.Sale>0?trigger+"出售背包里的鱼和贝壳。":"资金不足，去岸边"+trigger+"钓鱼。");
                if(act)
                {
                    if(afford)RequestPreset(part);
                    else if(data.Sale>0)SellCatch();
                    else if(fishing<=0)Fish();
                }
                return;
            }
            Hint("码头、大堂和客房都齐了    3 / 3",TouchMode?"点此打开委托，确认验收。":"按 G  打开委托，确认验收。");
            if(act)Panel(3);
        }
    }
}
