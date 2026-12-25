using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    public partial class IslandPlay
    {
        enum Step { None, Walk, Use, Cast, Build, Sleep, Book, Wish, Island, Sell, Exit }
        Step next;
        Plot goal;
        Kind plan;
        float placedUntil;
        Vector3 lastPlaced;
        void Suggest(string title,string detail,Step step=Step.None,string action=null)
        {
            next=step;
            Show("goalCount",false);
            Label("objective",title);
            Label("tip",detail);
            Show("next",step!=Step.None);
            if(step!=Step.None)Label("next",(Looking&&!TouchMode?"G    ":"")+action);
        }
        void Recommend(Kind kind,string detail)
        {
            plan=kind;
            var design=designs[(int)kind];
            if(!NativeStructure(kind)&&data.money<design.cost)
            {
                if(data.Sale>0)Suggest(design.label,words.lowFunds,Step.Sell,words.sell);
                else Suggest(design.label,words.lowFunds,Step.Cast,words.cast);
                return;
            }
            if(building && !erase && selected==kind)
                Suggest(design.label,detail+"  "+words.place);
            else Suggest(string.Format(words.buildGoal,design.label),detail,Step.Build,words.buildAction);
        }
        void FindGoal(Plot item,string title,string detail,string use)
        {
            goal=item;
            if(building){Suggest(title,detail,Step.Exit,words.leave);return;}
            float distance=Distance(actor.position,item.position);
            bool close=distance<Reach(item);
            Suggest(title,detail,close?Step.Use:Step.Walk,close?use:words.walk+"   "+Mathf.CeilToInt(distance)+" m");
            if(!close && MenuVisible)
            {
                var v=eye.WorldToViewportPoint(item.position+Vector3.up*1.25f);
                if(v.z<=0){v.x=1-v.x;v.y=0;}
                var mark=ui.Q("marker");
                mark.style.left=Mathf.Clamp(v.x*ui.contentRect.width-35,14,ui.contentRect.width-85);
                mark.style.top=Mathf.Clamp((1-v.y)*ui.contentRect.height-18,150,ui.contentRect.height-185);
                Label("marker",Mathf.CeilToInt(distance)+" m");
                Show("marker",true);
            }
        }
        float Reach(Plot p)=>p.kind<=Kind.Room?5.5f:p.kind==Kind.Shell?2.4f:2.6f;
        internal void Guide()
        {
            goal=null;
            Show("marker",false);
            if(Leading){Suggest(data.Follower.name+" · 跟随中","到餐桌旁选择「邀请」，或和客人说「再等等」");return;}
            if(data.opening.Completed&&data.Level<2)
            {
                Suggest(words.desk.upgrade,string.Format(words.desk.progress,data.Conches),Step.Island,words.desk.sections[4]);
                return;
            }
            if(data.Level>=2)
            {
                var guest=data.Current;
                if(guest!=null && !guest.BeforeBoat(data) && (guest.waiting || data.facilities.paths.Failed(guest)))
                {
                    Suggest(guest.name,words.desk.helpDesk,Step.Wish,words.desk.seeTask);
                    return;
                }
                foreach(var k in OpeningQuest.RequiredBuildings)
                    if(!data.facilities.Ready(k)){Recommend(data.facilities.Repair(k),words.desk.restore);return;}
                if(building){Suggest(words.ready,Status,Step.Exit,words.leave);return;}
                if(data.dinnerRewards.Count>0)Suggest(words.afternoon,words.desk.dinnerDone,Step.Wish,words.desk.claimDinner);
                else if(data.stay==Stay.Empty)Suggest(words.ready,words.guest,Step.Book,words.book);
                else if(data.stay==Stay.InRoom)Suggest(words.afternoon,Status,Step.Wish,words.wish);
                else if(data.stay==Stay.Finished&&data.Find(Kind.Home)!=null)Suggest(words.afternoon,Status,Step.Sleep,words.rest);
                else Suggest(words.stay,Status,Step.Book,words.book);
                return;
            }
            if(data.opening.Status==OpeningQuest.Stage.Ready)
            {
                Suggest(words.desk.openingTitle,words.desk.reviewReady,Step.Wish,words.desk.seeTask);
                return;
            }
            if(data.opening.Status==OpeningQuest.Stage.Offered)
            {
                Suggest(words.desk.openingTitle,words.desk.brief,Step.Wish,words.desk.seeTask);
                return;
            }
            Suggest(words.desk.openingTitle,words.desk.brief,Step.Wish,words.desk.seeTask);
        }
        internal void FollowGuide()
        {
            if(Leading||modal)return;
            if(data.Level<2 && !diving && !building){OpeningHint(true);return;}
            Guide();
            switch(next)
            {
                case Step.Walk: WalkTo(goal.position,1.3f);break;
                case Step.Use:
                    route?.Clear();destination=actor.position;
                    if(goal.Plant&&!goal.Mature&&held!=Item.Can){OpenBag(Item.Can);break;}
                    if(goal.kind==Kind.Shell||goal.kind==Kind.Home||goal.Plant&&goal.Mature)
                        WalkTo(goal.position,1.1f);
                    else UsePlot(goal);
                    break;
                case Step.Build: BeginBuild(plan);break;
                case Step.Exit: EndBuild();break;
                case Step.Cast: if(building)EndBuild(); if(held==Item.Rod)Fish();else OpenBag(Item.Rod);break;
                case Step.Book: Panel(2);break;
                case Step.Island: Panel(0);break;
                case Step.Wish: Panel(3);break;
                case Step.Sell: if(building)EndBuild();OpenBag();break;
                case Step.Sleep: WalkTo(data.Find(Kind.Home).position,1.05f);break;
            }
        }
    }
}
