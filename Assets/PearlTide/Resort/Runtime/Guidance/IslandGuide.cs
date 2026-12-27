using UnityEngine;
using UnityEngine.UIElements;

namespace PearlResort
{
    internal sealed class ShoreIslandGuideController
    {
        readonly IslandPlay _owner;
        internal ShoreIslandGuideController(IslandPlay _owner) => this._owner = _owner;

        internal void MarkTarget(Vector3 position,string label)
        {
            var mark=_owner.ui.Q("marker");
            if(IslandPlay.Distance(_owner.Position,position)<2.25f)return;
            var v=_owner.eye.WorldToViewportPoint(position);
            if(v.z<0)v.x=1-v.x;
            var rect=_owner.ui.contentRect;
            if(rect.width<200 || rect.height<320)return;
            bool edge=v.z<=0 || v.x<.06f || v.x>.94f;
            mark.style.left=Mathf.Clamp((edge?(v.x<.5f?0:1):v.x)*rect.width-48,16,rect.width-155);
            mark.style.top=Mathf.Clamp((edge?.48f:1-v.y)*rect.height-30,154,rect.height-154);
            int metres=Mathf.CeilToInt(IslandPlay.Distance(_owner.Position,position));
            _owner.ShoreUIFeature.Label("marker",(edge&&v.x<.5f?"◀  ":"")+label+"  "+metres+" m"+(edge&&v.x>=.5f?"  ▶":""));
            mark.AddToClassList("souvenir");
            _owner.ShoreUIFeature.Show("marker",true);
        }

        internal void Suggest(string title,string detail,IslandPlay.Step step=IslandPlay.Step.None,string action=null)
        {
            _owner.next=step;
            _owner.ShoreUIFeature.Show("goalCount",false);
            _owner.ShoreUIFeature.Label("objective",title);
            _owner.ShoreUIFeature.Label("tip",detail);
            _owner.ShoreUIFeature.Show("next",step!=IslandPlay.Step.None);
            if(step!=IslandPlay.Step.None)_owner.ShoreUIFeature.Label("next",action);
        }
        internal void Recommend(Kind kind,string detail)
        {
            _owner.plan=kind;
            var design=_owner.designs[(int)kind];
            Suggest(string.Format(_owner.words.buildGoal,design.label),detail,IslandPlay.Step.Build,_owner.words.buildAction);
        }
        void FindGoal(Plot item,string title,string detail,string use)
        {
            _owner.goal=item;
            float distance=IslandPlay.Distance(_owner.actor.position,item.position);
            bool close=distance<Reach(item);
            Suggest(title,detail,close?IslandPlay.Step.Use:IslandPlay.Step.Walk,close?use:_owner.words.walk+"   "+Mathf.CeilToInt(distance)+" m");
            if(!close && _owner.MenuVisible)
            {
                var v=_owner.eye.WorldToViewportPoint(item.position+Vector3.up*1.25f);
                if(v.z<=0){v.x=1-v.x;v.y=0;}
                var mark=_owner.ui.Q("marker");
                mark.style.left=Mathf.Clamp(v.x*_owner.ui.contentRect.width-35,14,_owner.ui.contentRect.width-85);
                mark.style.top=Mathf.Clamp((1-v.y)*_owner.ui.contentRect.height-18,150,_owner.ui.contentRect.height-185);
                _owner.ShoreUIFeature.Label("marker",Mathf.CeilToInt(distance)+" m");
                _owner.ShoreUIFeature.Show("marker",true);
            }
        }
        internal float Reach(Plot p)=>p.kind<=Kind.Room?5.5f:p.kind==Kind.Shell?2.4f:2.6f;
    }
}
